using System.Numerics;
using DynamicWidget.Helpers;
using DynamicWidget.Models;
using DynamicWidget.Services;
using DynamicWidget.Themes;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace DynamicWidget.Views;

/// <summary>
/// Player do Spotify: capa, título, artista, anterior/pausar/próxima e barra de progresso clicável.
/// Só mostra controles que funcionam: botões e barra seguem o que a sessão de mídia permite.
/// O preenchimento da barra é uma animação linear do compositor (zero CPU enquanto toca).
/// </summary>
public sealed partial class PlayerView : UserControl
{
    private readonly Visual _fillVisual;

    private MediaService? _media;
    private MediaSnapshot? _snapshot;
    private CrystalTheme? _theme;
    private ImageSource? _shownCover;
    private bool _active;

    public PlayerView()
    {
        InitializeComponent();

        _fillVisual = ElementCompositionPreview.GetElementVisual(TrackFill);
        _fillVisual.CenterPoint = Vector3.Zero; // cresce a partir da esquerda
        _fillVisual.Scale = new Vector3(0, 1, 1);
    }

    public void Initialize(MediaService media) => _media = media;

    /// <summary>
    /// Liga/desliga a animação da barra de progresso. Só precisa rodar com o player visível: escondido
    /// (cápsula compacta ou widget sem player) o compositor não fica redesenhando nada.
    /// </summary>
    public void SetActive(bool active)
    {
        if (_active == active) return;
        _active = active;
        if (_snapshot is not null) UpdateProgress(_snapshot);
    }

    public void ApplyTheme(CrystalTheme theme)
    {
        _theme = theme;

        TitleText.Foreground = UiHelpers.Brush(theme.Foreground);
        ArtistText.Foreground = UiHelpers.Brush(theme.Foreground, 0.65);
        CoverPlaceholder.Foreground = UiHelpers.Brush(theme.Foreground, 0.6);

        var buttons = UiHelpers.Brush(theme.Foreground);
        PreviousButton.Foreground = buttons;
        PlayPauseButton.Foreground = buttons;
        NextButton.Foreground = buttons;

        TrackBar.Background = UiHelpers.Brush(theme.Foreground, 0.18);
        TrackFill.Background = UiHelpers.Brush(theme.Accent);

        _shownCover = null; // força redesenhar a capa/placeholder com as cores novas
        if (_snapshot is not null) Update(_snapshot);
    }

    public void Update(MediaSnapshot snapshot)
    {
        _snapshot = snapshot;

        TitleText.Text = snapshot.Title;
        ArtistText.Text = string.IsNullOrWhiteSpace(snapshot.Artist) ? "Artista desconhecido" : snapshot.Artist;
        PlayPauseIcon.Glyph = snapshot.IsPlaying ? "" : "";

        PreviousButton.IsEnabled = snapshot.CanPrevious;
        NextButton.IsEnabled = snapshot.CanNext;
        PlayPauseButton.IsEnabled = snapshot.CanPlayPause;

        UpdateCover(snapshot.Cover);
        UpdateProgress(snapshot);
    }

    private void UpdateCover(ImageSource? cover)
    {
        if (ReferenceEquals(cover, _shownCover) && (cover is not null || CoverBorder.Background is not null)) return;
        _shownCover = cover;

        if (cover is not null)
        {
            CoverBorder.Background = UiHelpers.CoverBrush(cover);
            CoverPlaceholder.Visibility = Visibility.Collapsed;
        }
        else
        {
            CoverBorder.Background = _theme is null ? null : UiHelpers.Brush(_theme.Accent, 0.25);
            CoverPlaceholder.Visibility = Visibility.Visible;
        }
    }

    private void UpdateProgress(MediaSnapshot snapshot)
    {
        _fillVisual.StopAnimation("Scale.X");

        var duration = snapshot.Duration;
        var position = snapshot.EstimatePosition();
        var fraction = duration > TimeSpan.Zero ? Math.Clamp(position / duration, 0, 1) : 0;
        _fillVisual.Scale = new Vector3((float)fraction, 1, 1);

        if (_active && snapshot.IsPlaying && duration > TimeSpan.Zero && fraction < 1)
        {
            var compositor = _fillVisual.Compositor;
            var animation = compositor.CreateScalarKeyFrameAnimation();
            animation.InsertKeyFrame(0f, (float)fraction);
            animation.InsertKeyFrame(1f, 1f, compositor.CreateLinearEasingFunction());
            animation.Duration = duration - position;
            _fillVisual.StartAnimation("Scale.X", animation);
        }
    }

    // --- Controles ---------------------------------------------------------

    private async void Previous_Click(object sender, RoutedEventArgs e)
    {
        if (_media is not null) await _media.PreviousAsync();
    }

    private async void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_media is not null) await _media.PlayPauseAsync();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_media is not null) await _media.NextAsync();
    }

    private async void Track_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_media is null || _snapshot is not { CanSeek: true } snapshot || TrackHit.ActualWidth <= 0) return;

        e.Handled = true;
        var fraction = Math.Clamp(e.GetCurrentPoint(TrackHit).Position.X / TrackHit.ActualWidth, 0, 1);
        var target = TimeSpan.FromTicks((long)(fraction * snapshot.Duration.Ticks));

        // Resposta imediata na barra; o Windows confirma logo em seguida e o estado real substitui este.
        Update(snapshot with { Position = target, PositionTimestamp = DateTimeOffset.UtcNow });
        await _media.SeekAsync(target);
    }
}
