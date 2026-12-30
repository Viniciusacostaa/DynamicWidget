using DynamicWidget.Models;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Control;

namespace DynamicWidget.Services;

/// <summary>
/// Integração com o Spotify pelas APIs de mídia do Windows (GlobalSystemMediaTransportControls).
/// Não usa a API Web do Spotify: sem login, sem token e sem permissões extras. Funciona com o app do
/// Spotify para Windows aberto. É orientado a eventos: só consulta o Windows quando algo muda.
/// </summary>
public sealed class MediaService
{
    private readonly DispatcherQueue _dispatcher;
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;

    private bool _refreshing;
    private bool _refreshAgain;
    private string _coverKey = "";
    private ImageSource? _cover;

    public MediaSnapshot Current { get; private set; } = MediaSnapshot.Loading;

    /// <summary>Sempre disparado na thread de UI.</summary>
    public event EventHandler<MediaSnapshot>? Changed;

    public MediaService(DispatcherQueue dispatcher) => _dispatcher = dispatcher;

    public async void Start()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.SessionsChanged += (_, _) => RequestRefresh();
            _manager.CurrentSessionChanged += (_, _) => RequestRefresh();
        }
        catch
        {
            Publish(MediaSnapshot.Disconnected);
            return;
        }

        RequestRefresh();
    }

    // --- Comandos ----------------------------------------------------------

    public Task PlayPauseAsync() => RunAsync(s => s.TryTogglePlayPauseAsync().AsTask());
    public Task NextAsync() => RunAsync(s => s.TrySkipNextAsync().AsTask());
    public Task PreviousAsync() => RunAsync(s => s.TrySkipPreviousAsync().AsTask());
    public Task SeekAsync(TimeSpan position) => RunAsync(s => s.TryChangePlaybackPositionAsync(position.Ticks).AsTask());

    private async Task RunAsync(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> command)
    {
        var session = _session;
        if (session is null) return;

        try
        {
            await command(session);
        }
        catch
        {
            // Sessão encerrada no meio do comando: o refresh abaixo atualiza o estado.
        }

        RequestRefresh();
    }

    // --- Atualização -------------------------------------------------------

    private void RequestRefresh()
    {
        _dispatcher.TryEnqueue(async () =>
        {
            if (_refreshing)
            {
                _refreshAgain = true; // junta rajadas de eventos numa única nova leitura
                return;
            }

            _refreshing = true;
            try
            {
                do
                {
                    _refreshAgain = false;
                    await RefreshCoreAsync();
                }
                while (_refreshAgain);
            }
            catch
            {
                Publish(MediaSnapshot.Disconnected);
            }
            finally
            {
                _refreshing = false;
            }
        });
    }

    private async Task RefreshCoreAsync()
    {
        var spotify = FindSpotifySession();
        if (!ReferenceEquals(spotify, _session))
        {
            Detach();
            _session = spotify;
            Attach();
        }

        var session = _session;
        if (session is null)
        {
            _coverKey = "";
            _cover = null;
            Publish(MediaSnapshot.Disconnected);
            return;
        }

        var properties = await session.TryGetMediaPropertiesAsync();
        if (properties is null || string.IsNullOrWhiteSpace(properties.Title))
        {
            Publish(MediaSnapshot.NoTrack);
            return;
        }

        var key = $"{properties.Title}|{properties.Artist}|{properties.AlbumTitle}";
        if (key != _coverKey || _cover is null) // capa pode chegar depois do título: tenta de novo
        {
            _cover = await LoadCoverAsync(properties);
            _coverKey = key;
        }

        var playback = session.GetPlaybackInfo();
        var timeline = session.GetTimelineProperties();
        var controls = playback.Controls;
        var duration = timeline.EndTime - timeline.StartTime;

        Publish(new MediaSnapshot
        {
            Status = MediaStatus.Ready,
            Title = properties.Title,
            Artist = properties.Artist ?? "",
            IsPlaying = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            Duration = duration > TimeSpan.Zero ? duration : TimeSpan.Zero,
            Position = timeline.Position - timeline.StartTime,
            PositionTimestamp = timeline.LastUpdatedTime,
            CanSeek = controls.IsPlaybackPositionEnabled && duration > TimeSpan.Zero,
            CanPrevious = controls.IsPreviousEnabled,
            CanNext = controls.IsNextEnabled,
            CanPlayPause = controls.IsPlayEnabled || controls.IsPauseEnabled,
            Cover = _cover
        });
    }

    private GlobalSystemMediaTransportControlsSession? FindSpotifySession()
    {
        if (_manager is null) return null;

        foreach (var session in _manager.GetSessions())
        {
            if (session.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
            {
                return session;
            }
        }

        return null;
    }

    private void Attach()
    {
        if (_session is null) return;
        _session.MediaPropertiesChanged += OnSessionChanged;
        _session.PlaybackInfoChanged += OnSessionChanged;
        _session.TimelinePropertiesChanged += OnSessionChanged;
    }

    private void Detach()
    {
        if (_session is null) return;
        _session.MediaPropertiesChanged -= OnSessionChanged;
        _session.PlaybackInfoChanged -= OnSessionChanged;
        _session.TimelinePropertiesChanged -= OnSessionChanged;
    }

    private void OnSessionChanged(GlobalSystemMediaTransportControlsSession sender, object args) => RequestRefresh();

    // --- Capa --------------------------------------------------------------

    private async Task<ImageSource?> LoadCoverAsync(GlobalSystemMediaTransportControlsSessionMediaProperties properties)
    {
        try
        {
            var thumbnail = properties.Thumbnail;
            if (thumbnail is null) return null;

            using var stream = await thumbnail.OpenReadAsync();
            var decoder = await BitmapDecoder.CreateAsync(stream);

            // Decodifica já reduzido (no máximo 256 px) fora da thread de UI.
            var scale = Math.Min(1.0, 256.0 / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
            var width = Math.Max(1, (int)Math.Round(decoder.PixelWidth * scale));
            var height = Math.Max(1, (int)Math.Round(decoder.PixelHeight * scale));
            var transform = new BitmapTransform
            {
                ScaledWidth = (uint)width,
                ScaledHeight = (uint)height,
                InterpolationMode = BitmapInterpolationMode.Fant
            };
            var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
            var pixels = data.DetachPixelData();

            var (cropX, cropY, cropSize) = FindArtwork(pixels, width, height);
            var cropped = new byte[cropSize * cropSize * 4];
            for (var row = 0; row < cropSize; row++)
            {
                Buffer.BlockCopy(pixels, ((cropY + row) * width + cropX) * 4, cropped, row * cropSize * 4, cropSize * 4);
            }

            var bitmap = SoftwareBitmap.CreateCopyFromBuffer(cropped.AsBuffer(), BitmapPixelFormat.Bgra8,
                cropSize, cropSize, BitmapAlphaMode.Premultiplied);

            // SoftwareBitmapSource precisa ser criado na thread de UI.
            return await OnUiAsync(async () =>
            {
                var source = new SoftwareBitmapSource();
                await source.SetBitmapAsync(bitmap);
                return (ImageSource?)source;
            });
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// A miniatura que o Spotify entrega ao Windows tem a capa menor, no alto, sobre fundo transparente e com o
    /// logo do Spotify embaixo. Quando os cantos de cima são transparentes, recorta só o quadrado da capa;
    /// senão (capa normal, sem moldura), usa a imagem inteira.
    /// </summary>
    private static (int X, int Y, int Size) FindArtwork(byte[] pixels, int width, int height)
    {
        int Alpha(int x, int y) => pixels[(y * width + x) * 4 + 3];
        var full = (0, 0, Math.Min(width, height));

        if (Alpha(0, 0) > 16 || Alpha(width - 1, 0) > 16) return full;

        // Linha de referência a 1/4 da altura: atravessa a capa, não o logo.
        var probe = height / 4;
        var left = 0;
        while (left < width && Alpha(left, probe) <= 16) left++;
        var right = width - 1;
        while (right > left && Alpha(right, probe) <= 16) right--;

        var size = right - left + 1;
        if (size < width * 0.3 || size >= width) return full;

        var top = 0;
        var center = left + size / 2;
        while (top < height && Alpha(center, top) <= 16) top++;
        if (top + size > height) return full;

        return (left, top, size);
    }
    private Task<T> OnUiAsync<T>(Func<Task<T>> work)
    {
        var completion = new TaskCompletionSource<T>();
        var queued = _dispatcher.TryEnqueue(async () =>
        {
            try
            {
                completion.SetResult(await work());
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });

        if (!queued) completion.SetException(new InvalidOperationException("Fila de UI indisponível."));
        return completion.Task;
    }

    private void Publish(MediaSnapshot snapshot)
    {
        _dispatcher.TryEnqueue(() =>
        {
            Current = snapshot;
            Changed?.Invoke(this, snapshot);
        });
    }
}
