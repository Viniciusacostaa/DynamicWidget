using DynamicWidget.Helpers;
using DynamicWidget.Models;
using DynamicWidget.Services;
using DynamicWidget.Themes;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace DynamicWidget.Views;

/// <summary>Janela de configurações. Cada escolha é aplicada na hora no widget e salva em disco.</summary>
public sealed partial class SettingsWindow : Window
{
    private readonly SettingsService _settings;
    private bool _loading = true;

    public SettingsWindow(SettingsService settings)
    {
        _settings = settings;
        InitializeComponent();

        SystemBackdrop = new DesktopAcrylicBackdrop(); // fundo fosco; o tema do widget entra por cima
        ExtendsContentIntoTitleBar = true;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico")); // barra de tarefas e Alt+Tab
        PlaceOnScreen();
        settings.Changed += OnSettingsChanged;
        Closed += (_, _) => settings.Changed -= OnSettingsChanged;

        // A chave do registro é a verdade sobre a inicialização (o usuário pode ter mudado fora do app).
        var startup = StartupService.IsEnabled();
        if (startup != settings.Current.StartWithWindows)
        {
            settings.Update(s => s.StartWithWindows = startup);
        }

        LoadControls();
        ApplyTheme();
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => ApplyTheme();

    /// <summary>Preenche os controles com as configurações atuais (sem disparar alterações).</summary>
    private void LoadControls()
    {
        _loading = true;
        var s = _settings.Current;

        StyleOptions.SelectedIndex = (int)s.Style;
        TopOffsetSlider.Value = s.TopOffset;
        TopOffsetSlider.IsEnabled = s.Style == WidgetStyle.Island;
        LayerOptions.SelectedIndex = s.AlwaysOnTop ? 0 : 1;

        ThemeOptions.SelectedIndex = (int)s.Theme;
        OpacitySlider.Value = Math.Round(s.BackgroundOpacity * 100);
        AccentOptions.SelectedIndex = (int)s.Accent;
        ShadowToggle.IsOn = s.ShowShadow;

        MusicToggle.IsOn = s.ShowMusic;
        CalendarToggle.IsOn = s.ShowCalendar;
        ClockToggle.IsOn = s.ShowClock;
        CoverToggle.IsOn = s.ShowCompactCover;
        CoverToggle.IsEnabled = s.ShowMusic;
        ClockOptions.SelectedIndex = (int)s.ClockFormat;

        ExpandDelaySlider.Value = s.ExpandDelayMs;
        CollapseDelaySlider.Value = s.CollapseDelayMs;
        MotionOptions.SelectedIndex = (int)s.Motion;
        IdleToggle.IsOn = s.IdleFadeEnabled;
        IdleHideToggle.IsOn = s.IdleHideContent;
        IdleDelaySlider.Value = s.IdleDelaySeconds;
        IdleOpacitySlider.Value = Math.Round(s.IdleOpacity * 100);
        IdleDelaySlider.IsEnabled = IdleOpacitySlider.IsEnabled = IdleHideToggle.IsEnabled = s.IdleFadeEnabled;

        StartupToggle.IsOn = s.StartWithWindows;
        _loading = false;
    }

    /// <summary>Lê todos os controles de uma vez e grava. Simples e sem risco de esquecer um campo.</summary>
    private void SaveControls()
    {
        if (_loading) return;

        _settings.Update(s =>
        {
            if (StyleOptions.SelectedIndex >= 0) s.Style = (WidgetStyle)StyleOptions.SelectedIndex;
            s.TopOffset = TopOffsetSlider.Value;
            if (LayerOptions.SelectedIndex >= 0) s.AlwaysOnTop = LayerOptions.SelectedIndex == 0;

            if (ThemeOptions.SelectedIndex >= 0) s.Theme = (CrystalThemeKind)ThemeOptions.SelectedIndex;
            s.BackgroundOpacity = OpacitySlider.Value / 100;
            if (AccentOptions.SelectedIndex >= 0) s.Accent = (AccentChoice)AccentOptions.SelectedIndex;
            s.ShowShadow = ShadowToggle.IsOn;

            s.ShowMusic = MusicToggle.IsOn;
            s.ShowCalendar = CalendarToggle.IsOn;
            s.ShowClock = ClockToggle.IsOn;
            s.ShowCompactCover = CoverToggle.IsOn;
            if (ClockOptions.SelectedIndex >= 0) s.ClockFormat = (ClockFormat)ClockOptions.SelectedIndex;

            s.ExpandDelayMs = (int)ExpandDelaySlider.Value;
            s.CollapseDelayMs = (int)CollapseDelaySlider.Value;
            if (MotionOptions.SelectedIndex >= 0) s.Motion = (MotionStyle)MotionOptions.SelectedIndex;
            s.IdleFadeEnabled = IdleToggle.IsOn;
            s.IdleHideContent = IdleHideToggle.IsOn;
            s.IdleDelaySeconds = IdleDelaySlider.Value;
            s.IdleOpacity = IdleOpacitySlider.Value / 100;
        });

        // Controles que dependem de outros
        TopOffsetSlider.IsEnabled = StyleOptions.SelectedIndex == (int)WidgetStyle.Island;
        CoverToggle.IsEnabled = MusicToggle.IsOn;
        IdleDelaySlider.IsEnabled = IdleOpacitySlider.IsEnabled = IdleHideToggle.IsEnabled = IdleToggle.IsOn;
    }

    private void Any_SelectionChanged(object sender, SelectionChangedEventArgs e) => SaveControls();
    private void Any_ValueChanged(object sender, RangeBaseValueChangedEventArgs e) => SaveControls();
    private void Any_Toggled(object sender, RoutedEventArgs e) => SaveControls();

    /// <summary>Fundo da janela no tema escolhido; controles padrão seguem claro/escuro.</summary>
    private void ApplyTheme()
    {
        var theme = CrystalThemes.Create(_settings.Current);

        PageRoot.RequestedTheme = theme.IsLight ? ElementTheme.Light : ElementTheme.Dark;
        PageRoot.Background = UiHelpers.VerticalGradient(theme.Fill, theme.IsLight ? 0.88 : 0.92);

        var titleBar = AppWindow.TitleBar;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = theme.Foreground;
        titleBar.ButtonInactiveForegroundColor = UiHelpers.WithOpacity(theme.Foreground, 0.5);
    }

    private void PlaceOnScreen()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;

        var area = DisplayArea.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(hwnd), DisplayAreaFallback.Primary);
        var work = area.WorkArea;
        var width = (int)(440 * scale);
        var height = Math.Min((int)(760 * scale), work.Height - (int)(40 * scale));

        AppWindow.MoveAndResize(new RectInt32(
            work.X + (work.Width - width) / 2,
            work.Y + (work.Height - height) / 2,
            width,
            height));
    }

    private void Startup_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;

        var wanted = StartupToggle.IsOn;
        if (StartupService.SetEnabled(wanted))
        {
            StartupError.Visibility = Visibility.Collapsed;
            _settings.Update(s => s.StartWithWindows = wanted);
            return;
        }

        // Falhou (política do sistema, antivírus...): volta o botão ao estado real e avisa.
        _loading = true;
        StartupToggle.IsOn = !wanted;
        _loading = false;
        StartupError.Visibility = Visibility.Visible;
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _settings.Reset(); // mantém a inicialização com o Windows (é o registro que manda)
        LoadControls();
    }

    private void Quit_Click(object sender, RoutedEventArgs e)
    {
        _settings.Flush();
        Application.Current.Exit();
    }
}
