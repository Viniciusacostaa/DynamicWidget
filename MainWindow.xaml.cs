using System.Numerics;
using DynamicWidget.Animations;
using DynamicWidget.Helpers;
using DynamicWidget.Models;
using DynamicWidget.Services;
using DynamicWidget.Themes;
using DynamicWidget.Views;
using Microsoft.UI.Composition;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace DynamicWidget;

public sealed partial class MainWindow : Window
{
    // Geometria fixa, em DIPs
    private const float CompactClockWidth = 64;
    private const float CompactClockHeight = 38;
    private const float CompactCoverSize = 22;
    private const float PlayerWidth = 340;       // seção de música (esquerda)
    private const float MusicHeight = 136;
    private const float InfoGap = 8;             // entre a música e a seção da direita
    private const float InfoRightPadding = 14;
    private const float CalendarInfoWidth = 244; // calendário (+ relógio)
    private const float ClockInfoWidth = 112;    // só relógio
    private const float DividerHeight = 60;
    private const float StatusHeight = 18;
    private const float MaxTopOffset = 30;       // distância máxima do topo no estilo Ilha
    private const float MaxContentHeight = 170;

    // No estilo Notch a janela começa um pouco acima da tela: a primeira linha de pixels de uma janela sem borda
    // não é desenhada no Windows 10, e isso deixava um vão de 1 px entre a tela e o notch.
    private const float NotchBleed = 4;

    // Sombra macia (pequena de propósito: a área dela bloqueia cliques, ver ApplyInteractiveRegion)
    private static readonly float[] ShadowLayerSpread = { 1f, 2.5f, 4.5f, 7f };
    private static readonly float[] ShadowLayerAlpha = { 0.40f, 0.24f, 0.13f, 0.06f };
    private const float ShadowOffsetY = 2;
    private const float ShadowPadSide = 10;
    private const float ShadowPadTop = 6;
    private const float ShadowPadBottom = 14;

    // Janela transparente de largura fixa, simétrica: a cápsula cresce a partir do centro.
    private const float WindowWidth = PlayerWidth + InfoGap + CalendarInfoWidth + InfoRightPadding + 2 * 18;
    private const float MaxWindowHeight = MaxTopOffset + MaxContentHeight + ShadowPadBottom + 4;

    // Folga da área de hover em volta da cápsula
    private const double HitPadding = 3;

    private readonly SettingsService _settings;
    private readonly IntPtr _hwnd;
    private readonly WindowPlacementService _placement;
    private readonly CapsuleInteractionController _interaction;

    private readonly Compositor _compositor;
    private readonly CompositionRoundedRectangleGeometry _geometry;
    private readonly CompositionRoundedRectangleGeometry[] _shadowGeometries;
    private readonly Visual _rootVisual;
    private readonly Visual _contentVisual;
    private readonly Visual _compactVisual;
    private readonly Visual _compactCoverVisual;
    private readonly Visual _playerVisual;
    private readonly Visual _dividerVisual;
    private readonly Visual _infoVisual;
    private readonly Visual _statusVisual;
    private readonly Dictionary<UIElement, CompositionAnimation> _motions = new();
    private readonly DispatcherTimer _idleTimer = new();

    private MediaSnapshot _snapshot = MediaSnapshot.Loading;
    private CrystalTheme? _theme;
    private object? _themeKey;
    private object? _layoutKey;
    private ImageSource? _compactCoverSource;
    private SettingsWindow? _settingsWindow;

    private bool _dimmed;
    private bool _compactWasVisible = true;
    private bool _playerWasVisible;
    private bool _infoWasVisible;
    private bool _statusWasVisible;
    private int _animationVersion;
    private bool _chromeApplied;

    private readonly record struct Layout(float Width, float Height, float Radius);

    public MainWindow(SettingsService settings, ClockService clock, MediaService media)
    {
        _settings = settings;
        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);

        SystemBackdrop = new WinUIEx.TransparentTintBackdrop(); // janela transparente de verdade
        ConfigureChrome(AppWindow);

        _placement = new WindowPlacementService(AppWindow, _hwnd) { TopMargin = 0 };

        _rootVisual = ElementCompositionPreview.GetElementVisual(Root);
        _compositor = _rootVisual.Compositor;
        _compactVisual = ElementCompositionPreview.GetElementVisual(CompactClock);
        _compactCoverVisual = ElementCompositionPreview.GetElementVisual(CompactCover);
        _playerVisual = ElementCompositionPreview.GetElementVisual(Player);
        _dividerVisual = ElementCompositionPreview.GetElementVisual(Divider);
        _infoVisual = ElementCompositionPreview.GetElementVisual(Info);
        _statusVisual = ElementCompositionPreview.GetElementVisual(StatusText);

        _geometry = _compositor.CreateRoundedRectangleGeometry();

        // Geometrias da sombra presas à da cápsula por expressões: seguem a animação no compositor e,
        // em repouso, não são reavaliadas.
        _shadowGeometries = ShadowLayerSpread.Select(spread =>
        {
            var shadow = _compositor.CreateRoundedRectangleGeometry();
            shadow.StartAnimation("Size", Follow(FormattableString.Invariant($"g.Size + Vector2({2 * spread}, {2 * spread})")));
            shadow.StartAnimation("Offset", Follow(FormattableString.Invariant($"g.Offset + Vector2({-spread}, {ShadowOffsetY - spread})")));
            shadow.StartAnimation("CornerRadius", Follow(FormattableString.Invariant($"g.CornerRadius + Vector2({spread}, {spread})")));
            return shadow;
        }).ToArray();

        // O conteúdo é recortado pela própria geometria da cápsula: ao recolher, nada fica para fora dela.
        _contentVisual = ElementCompositionPreview.GetElementVisual(ContentHost);
        _contentVisual.Clip = _compositor.CreateGeometricClip(_geometry);

        // Centro das escalas de entrada/saída (no visual do compositor: o CenterPoint do elemento XAML
        // não pode ser usado junto com GetElementVisual)
        _playerVisual.CenterPoint = new Vector3(PlayerWidth / 2, MusicHeight / 2, 0);

        _interaction = new CapsuleInteractionController(
            expand: () => AnimateLayout(fromCompact: true),
            collapse: () => AnimateLayout(fromCompact: false),
            isCursorInside: IsCursorInsideInteractiveArea);

        // Conteúdo
        CompactClock.Initialize(clock);
        Info.Initialize(clock);
        Player.Initialize(media);
        media.Changed += OnMediaChanged;
        _snapshot = media.Current;
        UpdateStatusText();

        // Estado inicial: compacto
        _playerVisual.Opacity = 0;
        _dividerVisual.Opacity = 0;
        _infoVisual.Opacity = 0;
        _statusVisual.Opacity = 0;
        _compactVisual.Opacity = 1;
        _compactCoverVisual.Opacity = 0;

        if (_snapshot.Status == MediaStatus.Ready) Player.Update(_snapshot);
        ApplySettings(initial: true);
        settings.Changed += (_, _) => ApplySettings(initial: false);

        // Opacidade por inatividade: o primeiro ciclo começa na abertura
        _idleTimer.Tick += IdleTimer_Tick;
        if (S.IdleFadeEnabled) _idleTimer.Start();

        // Alguns ajustes de estilo precisam ser reaplicados quando a janela é mostrada pela primeira vez.
        Activated += (_, _) =>
        {
            if (_chromeApplied) return;
            _chromeApplied = true;
            NativeMethods.MakeBorderlessPopup(_hwnd);
            ApplyZOrder();
            ApplyInteractiveRegion();
        };

        Closed += (_, _) =>
        {
            _interaction.Stop();
            _idleTimer.Stop();
            _settingsWindow?.Close();
            _settings.Flush();
        };
    }

    private void ConfigureChrome(AppWindow appWindow)
    {
        ExtendsContentIntoTitleBar = true;

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = _settings.Current.AlwaysOnTop;
        }

        appWindow.IsShownInSwitchers = false; // fora da barra de tarefas e do Alt+Tab
        NativeMethods.MakeBorderlessPopup(_hwnd);
    }

    /// <summary>Sobre todos os apps (topmost) ou só na área de trabalho (atrás de todas as janelas).</summary>
    private void ApplyZOrder()
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter && presenter.IsAlwaysOnTop != S.AlwaysOnTop)
        {
            presenter.IsAlwaysOnTop = S.AlwaysOnTop;
        }

        if (S.AlwaysOnTop) NativeMethods.BringToTop(_hwnd);
        else NativeMethods.SendToBottom(_hwnd);
    }

    // --- Configurações -----------------------------------------------------

    private WidgetSettings S => _settings.Current;
    private bool Notch => S.Style == WidgetStyle.Notch;

    /// <summary>Topo visível da cápsula (DIPs): colado na borda no estilo Notch.</summary>
    private float Top => Notch ? NotchBleed : (float)Math.Clamp(S.TopOffset, 0, MaxTopOffset);

    private float CompactWidth => Notch ? 184 : 170;
    private float CompactHeight => Notch ? 34 : 38;
    private float WindowHeight => Top + MaxContentHeight + ShadowPadBottom + 4;

    private bool HasCalendar => S.ShowCalendar;
    private bool HasInfo => S.ShowCalendar || S.ShowClock;
    private float InfoWidth => S.ShowCalendar ? CalendarInfoWidth : S.ShowClock ? ClockInfoWidth : 0;
    private float InfoHeight => S.ShowCalendar && S.ShowClock ? 124 : S.ShowCalendar ? 62 : S.ShowClock ? 96 : 0;

    private bool PlayerAvailable => _snapshot.Status == MediaStatus.Ready;
    private bool ShowPlayer => S.ShowMusic && PlayerAvailable;
    private bool ShowStatus => S.ShowMusic && !PlayerAvailable;
    private bool ShowCompactCover => ShowPlayer && S.ShowCompactCover;

    /// <summary>Aplica só o que mudou: tema, layout ou comportamento.</summary>
    private void ApplySettings(bool initial)
    {
        var s = S;

        CapsuleMotion.SetStyle(s.Motion);
        _interaction.SetDelays(TimeSpan.FromMilliseconds(s.ExpandDelayMs), TimeSpan.FromMilliseconds(s.CollapseDelayMs));
        _idleTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(s.IdleDelaySeconds, 0.5, 60));
        if (!s.IdleFadeEnabled)
        {
            _idleTimer.Stop();
            WakeUp();
        }

        if (_dimmed) ApplyIdleContent(); // opção mudou com o widget já inativo
        if (!initial) ApplyZOrder(); // sobrepor tudo / só na área de trabalho

        var themeKey = (s.Theme, s.BackgroundOpacity, s.Accent, s.ShowShadow);
        if (!Equals(themeKey, _themeKey))
        {
            _themeKey = themeKey;
            ApplyTheme(CrystalThemes.Create(s));
        }

        CompactClock.ApplyFormat(s.ClockFormat);
        Info.ApplyFormat(s.ClockFormat);

        var layoutKey = (s.Style, s.TopOffset, s.ShowMusic, s.ShowCalendar, s.ShowClock, s.ShowCompactCover);
        if (!Equals(layoutKey, _layoutKey))
        {
            _layoutKey = layoutKey;
            _placement.TopMargin = Notch ? -NotchBleed : 0;
            _placement.SetSize(WindowWidth, WindowHeight);

            Info.SetSections(s.ShowCalendar, s.ShowClock);
            Info.Width = Math.Max(1, InfoWidth);
            Info.Height = Math.Max(1, InfoHeight);
            _infoVisual.CenterPoint = new Vector3(InfoWidth / 2, InfoHeight / 2, 0);
            UpdateCompactCover(force: true);

            if (initial) SnapToLayout();
            AnimateLayout(fromCompact: false);
        }
    }

    private void ApplyTheme(CrystalTheme theme)
    {
        _theme = theme;

        // Pincéis novos sobre a mesma geometria: a cápsula não perde o tamanho atual nem a animação em curso.
        var glass = _compositor.CreateSpriteShape(_geometry);
        glass.FillBrush = CreateGradient(theme.Fill);
        glass.StrokeBrush = CreateGradient(theme.Border);
        glass.StrokeThickness = 1f;

        var sheen = _compositor.CreateSpriteShape(_geometry);
        sheen.FillBrush = CreateGradient(theme.Sheen);

        var shapes = _compositor.CreateShapeVisual();
        shapes.Size = new Vector2(WindowWidth, MaxWindowHeight);

        // Sombra macia: camadas pretas muito transparentes, cada vez maiores, que somadas fazem um degradê.
        // (DropShadow/LayerVisual não serve aqui: deixa a janela transparente com fundo preto.)
        if (theme.ShadowOpacity > 0)
        {
            for (var i = 0; i < _shadowGeometries.Length; i++)
            {
                var layer = _compositor.CreateSpriteShape(_shadowGeometries[i]);
                var alpha = (byte)Math.Round(255 * ShadowLayerAlpha[i] * theme.ShadowOpacity);
                layer.FillBrush = _compositor.CreateColorBrush(Windows.UI.Color.FromArgb(alpha, 0, 0, 0));
                shapes.Shapes.Add(layer);
            }
        }

        shapes.Shapes.Add(glass);
        shapes.Shapes.Add(sheen);
        ElementCompositionPreview.SetElementChildVisual(CapsuleHost, shapes);

        CompactClock.ApplyTheme(theme);
        Info.ApplyTheme(theme);
        Player.ApplyTheme(theme);
        Divider.Fill = UiHelpers.Brush(theme.Foreground, 0.14);
        StatusText.Foreground = UiHelpers.Brush(theme.Foreground, 0.65);

        UpdateCompactCover(force: true);
    }

    private ExpressionAnimation Follow(string expression)
    {
        var animation = _compositor.CreateExpressionAnimation(expression);
        animation.SetReferenceParameter("g", _geometry);
        return animation;
    }

    private CompositionLinearGradientBrush CreateGradient(GradientStopDef[] stops)
    {
        var brush = _compositor.CreateLinearGradientBrush();
        brush.MappingMode = CompositionMappingMode.Relative; // relativo à própria cápsula, mesmo com o tamanho animando
        brush.StartPoint = new Vector2(0, 0);
        brush.EndPoint = new Vector2(0, 1);

        foreach (var stop in stops)
        {
            brush.ColorStops.Add(_compositor.CreateColorGradientStop(stop.Offset, stop.Color));
        }

        return brush;
    }

    // --- Estado e layout ---------------------------------------------------

    private Layout CompactLayout() => new(CompactWidth, CompactHeight, Notch ? 14 : CompactHeight / 2);

    private Layout CurrentLayout()
    {
        if (!_interaction.IsExpanded) return CompactLayout();

        if (ShowPlayer)
        {
            var width = PlayerWidth + (HasInfo ? InfoGap + InfoWidth + InfoRightPadding : 0);
            return new Layout(width, MusicHeight, Notch ? 30 : 40); // música à esquerda, calendário/relógio à direita
        }

        if (!HasInfo && !ShowStatus) return CompactLayout(); // nada a mostrar: continua compacto

        // Sem música: calendário/relógio sozinhos, sem área vazia de player
        var w = Math.Max(HasInfo ? InfoWidth + 40 : 0, ShowStatus ? 220 : 0);
        var h = 12 + (HasInfo ? InfoHeight : 0) + (ShowStatus ? StatusHeight + 6 : 0) + 10;
        return new Layout(w, h, Math.Min(Notch ? 28 : 38, h / 2));
    }

    /// <summary>Borda esquerda da cápsula (DIPs): sempre centralizada, cresce igualmente para os dois lados.</summary>
    private static float CapsuleLeft(Layout layout) => (WindowWidth - layout.Width) / 2;

    /// <summary>
    /// No estilo Notch a forma é esticada para cima da borda da janela: os cantos de cima ficam fora da tela
    /// (retos, colados no topo) e só os de baixo aparecem arredondados.
    /// </summary>
    private (Vector2 Offset, Vector2 Size) CapsuleGeometry(Layout layout)
    {
        var extension = Notch ? layout.Radius + 2 : 0;
        return (new Vector2(CapsuleLeft(layout), Top - extension), new Vector2(layout.Width, layout.Height + extension));
    }

    private void OnMediaChanged(object? sender, MediaSnapshot snapshot)
    {
        var layoutChanged = PlayerAvailable != (snapshot.Status == MediaStatus.Ready);
        _snapshot = snapshot;

        if (snapshot.Status == MediaStatus.Ready) Player.Update(snapshot);
        UpdateStatusText();
        UpdateCompactCover(force: false);

        if (!layoutChanged) return; // atualizações de faixa/progresso não mexem no layout

        if (_interaction.IsExpanded)
        {
            AnimateLayout(fromCompact: false);
        }
        else
        {
            LayoutCompact(CapsuleLeft(CurrentLayout()), animate: true);
        }
    }

    private void UpdateStatusText()
    {
        StatusText.Text = _snapshot.Status switch
        {
            MediaStatus.Loading => "Conectando ao Spotify…",
            MediaStatus.Disconnected => "Spotify desconectado",
            MediaStatus.NoTrack => "Nenhuma faixa em reprodução",
            _ => ""
        };
    }

    /// <summary>Mini capa do estado compacto: reutiliza a mesma imagem já decodificada pelo serviço de mídia.</summary>
    private void UpdateCompactCover(bool force)
    {
        var cover = PlayerAvailable ? _snapshot.Cover : null;
        if (!force && ReferenceEquals(cover, _compactCoverSource)) return;
        _compactCoverSource = cover;

        CompactCover.Background = cover is not null
            ? UiHelpers.CoverBrush(cover)
            : _theme is null ? null : UiHelpers.Brush(_theme.Accent, 0.35);
    }

    // --- Animação (compositor: GPU, fora da UI thread) ---------------------

    /// <summary>Coloca a cápsula direto no estado atual, sem animação (abertura do app).</summary>
    private void SnapToLayout()
    {
        var layout = CurrentLayout();
        var (offset, size) = CapsuleGeometry(layout);
        _geometry.Offset = offset;
        _geometry.Size = size;
        _geometry.CornerRadius = new Vector2(layout.Radius);
    }

    private void AnimateLayout(bool fromCompact)
    {
        ApplyZOrder();
        NativeMethods.ClearInteractiveRegion(_hwnd); // durante a transição a janela inteira é desenhada (cobre a mola)

        var layout = CurrentLayout();
        var expanded = _interaction.IsExpanded && layout != CompactLayout(); // sem nada a mostrar, continua compacto
        var left = CapsuleLeft(layout);
        var top = Top;
        var (offset, size) = CapsuleGeometry(layout);

        var playerVisible = expanded && ShowPlayer;
        var infoVisible = expanded && HasInfo;
        var statusVisible = expanded && ShowStatus;

        var version = ++_animationVersion;
        var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);

        // Cápsula
        _geometry.StartAnimation("Size", CapsuleMotion.Shape(_compositor, size));
        _geometry.StartAnimation("Offset", CapsuleMotion.Shape(_compositor, offset));
        _geometry.StartAnimation("CornerRadius", CapsuleMotion.Shape(_compositor, new Vector2(layout.Radius)));

        // Conteúdo acompanha a cápsula. Elementos que acabaram de aparecer entram direto na posição final.
        // Só as seções que ficam visíveis são reposicionadas. As que estão saindo ficam paradas onde estão
        // enquanto somem (e são recortadas pela cápsula que encolhe): antes elas pulavam para o centro da
        // forma pequena ainda visíveis, o que fazia a animação de recolher piscar e engasgar.
        var moveExisting = expanded && !fromCompact;
        if (playerVisible)
        {
            Place(Player, left, top, animate: moveExisting && _playerWasVisible);
            Place(Divider, left + PlayerWidth + InfoGap / 2, top + (MusicHeight - DividerHeight) / 2, animate: false);
        }

        if (infoVisible)
        {
            if (ShowPlayer)
            {
                Place(Info, left + PlayerWidth + InfoGap, top + (MusicHeight - InfoHeight) / 2,
                    animate: moveExisting && _infoWasVisible);
            }
            else
            {
                Place(Info, left + (layout.Width - InfoWidth) / 2, top + 12, animate: moveExisting && _infoWasVisible);
            }
        }

        if (statusVisible)
        {
            StatusText.Width = Math.Max(1, layout.Width);
            Place(StatusText, left, top + 12 + (HasInfo ? InfoHeight + 6 : 0), animate: moveExisting && _statusWasVisible);
        }

        if (!expanded) LayoutCompact(left, animate: false);

        // Seções: saem rápido; entram um pouco depois (a cápsula já abriu espaço), com leve escala.
        var enterDelay = TimeSpan.FromMilliseconds(fromCompact ? 120 : 60);
        Reveal(_playerVisual, playerVisible, _playerWasVisible, enterDelay);
        Reveal(_infoVisual, infoVisible, _infoWasVisible, enterDelay);
        Reveal(_statusVisual, statusVisible, _statusWasVisible, enterDelay);
        FadeTo(_dividerVisual, playerVisible && HasInfo ? 1f : 0f, enterDelay);

        // Compacto: some na hora ao expandir; volta depois que a cápsula já encolheu quase toda.
        var compactDelay = TimeSpan.FromMilliseconds(150);
        FadeTo(_compactVisual, expanded ? 0f : 1f, compactDelay);
        FadeTo(_compactCoverVisual, !expanded && ShowCompactCover ? 1f : 0f, compactDelay);

        _compactWasVisible = !expanded;
        _playerWasVisible = playerVisible;
        _infoWasVisible = infoVisible;
        _statusWasVisible = statusVisible;

        Player.IsHitTestVisible = playerVisible; // elementos escondidos não podem receber cliques
        Player.SetActive(playerVisible);         // barra de progresso só anima com o player visível
        Info.SetRunning(infoVisible);
        CompactClock.SetRunning(!expanded);

        batch.End();
        batch.Completed += (_, _) =>
        {
            // Se uma animação mais nova substituiu esta, o lote antigo "completa" na hora: ignorar.
            if (version != _animationVersion) return;
            ApplyInteractiveRegion();
        };
    }

    /// <summary>Estado compacto: com música, mini capa à esquerda e relógio à direita; sem música, só o relógio no centro.</summary>
    private void LayoutCompact(float left, bool animate)
    {
        var withCover = ShowCompactCover;
        var clockX = withCover
            ? left + CompactWidth - CompactClockWidth - 10
            : left + (CompactWidth - CompactClockWidth) / 2;
        var top = Top;

        Place(CompactClock, clockX, top + (CompactHeight - CompactClockHeight) / 2, animate && _compactWasVisible);
        Place(CompactCover, left + (Notch ? 12 : 9), top + (CompactHeight - CompactCoverSize) / 2, animate: false);

        if (animate && _compactWasVisible)
        {
            FadeTo(_compactCoverVisual, withCover ? 1f : 0f, TimeSpan.Zero);
        }
    }

    private void FadeTo(Visual visual, float to, TimeSpan enterDelay)
    {
        var animation = to > 0
            ? CapsuleMotion.Fade(_compositor, to, TimeSpan.FromMilliseconds(220), enterDelay)
            : CapsuleMotion.Fade(_compositor, to, TimeSpan.FromMilliseconds(120), TimeSpan.Zero);
        visual.StartAnimation("Opacity", animation);
    }

    /// <summary>Entrada/saída de uma seção: opacidade + escala sutil (0,94 → 1 ao entrar; 1 → 0,97 ao sair).</summary>
    private void Reveal(Visual visual, bool visible, bool wasVisible, TimeSpan enterDelay)
    {
        FadeTo(visual, visible ? 1f : 0f, enterDelay);
        if (visible == wasVisible) return;

        visual.StartAnimation("Scale", visible
            ? CapsuleMotion.Scale(_compositor, 0.94f, 1f, TimeSpan.FromMilliseconds(260), enterDelay)
            : CapsuleMotion.Scale(_compositor, null, 0.97f, TimeSpan.FromMilliseconds(120), TimeSpan.Zero));
    }

    /// <summary>Posiciona um elemento na janela (em DIPs) pela propriedade Translation, com mola ou direto.</summary>
    private void Place(UIElement element, float x, float y, bool animate)
    {
        var target = new Vector3(x, y, 0);

        if (_motions.Remove(element, out var previous))
        {
            element.StopAnimation(previous);
        }

        if (!animate)
        {
            element.Translation = target;
            return;
        }

        var motion = CapsuleMotion.Translation(_compositor, target);
        _motions[element] = motion;
        element.StartAnimation(motion);
    }

    // --- Opacidade por inatividade ----------------------------------------

    private void IdleTimer_Tick(object? sender, object e)
    {
        _idleTimer.Stop();
        if (!S.IdleFadeEnabled) return;

        if (IsCursorInsideInteractiveArea())
        {
            WakeUp();
            return;
        }

        var opacity = (float)Math.Clamp(S.IdleOpacity, 0.05, 1);
        _dimmed = true;
        var fade = CapsuleMotion.Fade(_compositor, opacity, TimeSpan.FromMilliseconds(700), TimeSpan.Zero);
        _rootVisual.StartAnimation("Opacity", fade); // gradual, na GPU

        // O relógio e o calendário recebem o mesmo fade explicitamente, para também desaparecerem.
        CompactClock.SetDimmed(true, opacity);
        Info.SetDimmed(true, opacity);
        ApplyIdleContent();
    }

    /// <summary>Inativo com "esconder informações": o conteúdo some por completo e fica só a forma da cápsula.</summary>
    private void ApplyIdleContent()
    {
        var hide = _dimmed && S.IdleHideContent;
        _contentVisual.StartAnimation("Opacity", CapsuleMotion.Fade(_compositor, hide ? 0f : 1f,
            TimeSpan.FromMilliseconds(hide ? 500 : 150), TimeSpan.Zero));
    }

    /// <summary>Cursor voltou: cancela o escurecimento (mesmo no meio da transição) e restaura a opacidade.</summary>
    private void WakeUp()
    {
        _idleTimer.Stop();
        if (!_dimmed) return;

        _dimmed = false;
        var restore = CapsuleMotion.Fade(_compositor, 1f, TimeSpan.FromMilliseconds(150), TimeSpan.Zero);
        _rootVisual.StartAnimation("Opacity", restore); // parte da opacidade atual
        CompactClock.SetDimmed(false, 1f);
        Info.SetDimmed(false, 1f);
        ApplyIdleContent();
        ApplyZOrder();
    }

    private void StartIdleCountdown()
    {
        if (!S.IdleFadeEnabled || _dimmed) return;
        _idleTimer.Stop();
        _idleTimer.Start();
    }

    // --- Área interativa ---------------------------------------------------
    // Duas áreas:
    //  • Hover: retângulo da cápsula (+ folga). É contra ela que se decide expandir/recolher/clicar.
    //    No estilo Notch ela vai até a borda da tela: encostar o mouse no topo já conta.
    //  • Região da janela (SetWindowRgn): hover + espaço da sombra. Ela também recorta o desenho, então precisa
    //    conter a sombra; fora dela os cliques passam para os outros apps. A faixa da sombra é mantida pequena.

    private RectInt32 ToWindowPixels(double left, double top, double right, double bottom)
    {
        var scale = _placement.Scale;
        var x = (int)Math.Floor(left * scale);
        var y = (int)Math.Floor(Math.Max(0, top) * scale);
        return new RectInt32(x, y, (int)Math.Ceiling(right * scale) - x, (int)Math.Ceiling(bottom * scale) - y);
    }

    private RectInt32 GetHoverRectInWindow()
    {
        var layout = CurrentLayout();
        var left = CapsuleLeft(layout);
        return ToWindowPixels(left - HitPadding, Notch ? 0 : Top - HitPadding,
            left + layout.Width + HitPadding, Top + layout.Height + HitPadding);
    }

    private void ApplyInteractiveRegion()
    {
        var layout = CurrentLayout();
        var left = CapsuleLeft(layout);
        var rect = ToWindowPixels(left - ShadowPadSide, Notch ? 0 : Top - ShadowPadTop,
            left + layout.Width + ShadowPadSide, Top + layout.Height + ShadowPadBottom);
        NativeMethods.SetInteractiveRegion(_hwnd, rect.X, rect.Y, rect.X + rect.Width, rect.Y + rect.Height);
    }

    /// <summary>Posição real do cursor contra a cápsula do estado lógico atual (não depende de eventos do XAML).</summary>
    private bool IsCursorInsideInteractiveArea()
    {
        if (!NativeMethods.GetCursorPos(out var cursor)) return false;

        var rect = GetHoverRectInWindow();
        var origin = _placement.Position;

        return cursor.X >= origin.X + rect.X && cursor.X < origin.X + rect.X + rect.Width
            && cursor.Y >= origin.Y + rect.Y && cursor.Y < origin.Y + rect.Y + rect.Height;
    }

    // --- Eventos de mouse (só "dicas"; a decisão final é do controlador e da posição real do cursor) ---

    private void Root_PointerEntered(object sender, PointerRoutedEventArgs e) => TrackPointer();

    /// <summary>
    /// A janela inclui a faixa da sombra, então entrar/sair da cápsula nem sempre gera Entered/Exited.
    /// O movimento do mouse dentro da janela é comparado com a cápsula (custo: um GetCursorPos).
    /// </summary>
    private void Root_PointerMoved(object sender, PointerRoutedEventArgs e) => TrackPointer();

    private void TrackPointer()
    {
        if (IsCursorInsideInteractiveArea())
        {
            WakeUp();
            _interaction.OnPointerEntered();
            return;
        }

        _interaction.OnPointerExited();
        if (!_idleTimer.IsEnabled) StartIdleCountdown();
    }

    private void Root_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        // Exited falso (ex.: a janela voltou ao topo ou mudou de região sob um cursor parado): ignorar.
        if (IsCursorInsideInteractiveArea()) return;

        _interaction.OnPointerExited();
        StartIdleCountdown(); // fora → escurece depois do tempo configurado (confirmado pela posição real do cursor)
    }

    private void Root_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (!IsCursorInsideInteractiveArea()) return; // clique na faixa da sombra não abre
        WakeUp();
        _interaction.OnClick();
    }

    /// <summary>Botão direito em qualquer ponto do widget abre as configurações (não conflita com os controles do player).</summary>
    private void Root_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        e.Handled = true;
        if (!IsCursorInsideInteractiveArea()) return;
        OpenSettings();
    }

    public void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_settings);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }

        _settingsWindow.Activate();
        NativeMethods.SetForegroundWindow(WindowNative.GetWindowHandle(_settingsWindow)); // vem para frente mesmo pedida por outra instância
    }
}
