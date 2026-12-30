using DynamicWidget.Themes;

namespace DynamicWidget.Models;

public enum ClockFormat
{
    Digital,
    Analog
}

/// <summary>Notch: colado na borda de cima, cantos superiores retos. Ilha: cápsula flutuante.</summary>
public enum WidgetStyle
{
    Notch,
    Island
}

/// <summary>Sensação da mola ao abrir/fechar.</summary>
public enum MotionStyle
{
    Smooth,
    Balanced,
    Bouncy
}

/// <summary>Cor de destaque (dia de hoje, progresso, ponteiro dos segundos). "Theme" usa a do tema.</summary>
public enum AccentChoice
{
    Theme,
    Blue,
    Purple,
    Green,
    Orange,
    Pink,
    Red,
    White
}

/// <summary>Preferências salvas em %LOCALAPPDATA%\DynamicWidget\settings.json.</summary>
public sealed class WidgetSettings
{
    // Formato e posição
    public WidgetStyle Style { get; set; } = WidgetStyle.Notch;
    public double TopOffset { get; set; } = 10; // só no estilo Ilha (DIPs)
    public bool AlwaysOnTop { get; set; } = true; // false = fica só na área de trabalho, atrás das outras janelas

    // Aparência
    public CrystalThemeKind Theme { get; set; } = CrystalThemeKind.Midnight;
    public double BackgroundOpacity { get; set; } = 1.0; // multiplica a opacidade do fundo do tema
    public AccentChoice Accent { get; set; } = AccentChoice.Theme;
    public bool ShowShadow { get; set; } = true;

    // Conteúdo
    public bool ShowMusic { get; set; } = true;
    public bool ShowCalendar { get; set; } = true;
    public bool ShowClock { get; set; } = true;
    public bool ShowCompactCover { get; set; } = true;
    public ClockFormat ClockFormat { get; set; } = ClockFormat.Digital;

    // Comportamento
    public int ExpandDelayMs { get; set; } = 500;
    public int CollapseDelayMs { get; set; } = 300;
    public MotionStyle Motion { get; set; } = MotionStyle.Balanced;
    public bool IdleFadeEnabled { get; set; } = true;
    public double IdleDelaySeconds { get; set; } = 2;
    public double IdleOpacity { get; set; } = 0.35;
    public bool IdleHideContent { get; set; } = true; // inativo: some relógio, capa etc.; fica só a forma

    // Sistema
    public bool StartWithWindows { get; set; }
}
