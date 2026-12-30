using DynamicWidget.Models;
using Windows.UI;

namespace DynamicWidget.Themes;

public enum CrystalThemeKind
{
    AeroCrystal,
    PurpleCrystal,
    BlackCrystal,
    Midnight
}

public readonly record struct GradientStopDef(float Offset, Color Color);

/// <summary>
/// Definição visual de um tema. Todos os temas usam exatamente a mesma estrutura de interface
/// (cápsula, contorno fino, brilho discreto no topo e sombra macia); só mudam estes valores.
/// Os gradientes são verticais (topo → base) e viram pincéis do compositor em <c>MainWindow</c>.
/// </summary>
public sealed record CrystalTheme
{
    public required string Name { get; init; }

    /// <summary>Corpo da cápsula (gradiente vertical).</summary>
    public required GradientStopDef[] Fill { get; init; }

    /// <summary>Contorno de 1 px: mais claro no topo, quase invisível embaixo.</summary>
    public required GradientStopDef[] Border { get; init; }

    /// <summary>Brilho muito discreto no terço superior da cápsula.</summary>
    public required GradientStopDef[] Sheen { get; init; }

    /// <summary>Texto, ícones e ponteiros.</summary>
    public required Color Foreground { get; init; }

    /// <summary>Destaque usado só em estados importantes (dia de hoje, progresso da música, ponteiro dos segundos).</summary>
    public required Color Accent { get; init; }

    /// <summary>Opacidade da sombra macia sob a cápsula (0 = sem sombra).</summary>
    public float ShadowOpacity { get; init; } = 0.45f;

    /// <summary>Tema claro (texto escuro): usado para escolher o modo claro/escuro da janela de configurações.</summary>
    public bool IsLight { get; init; }
}

public static class CrystalThemes
{
    public static CrystalTheme Create(CrystalThemeKind kind) => kind switch
    {
        // Vidro claro azulado, ao estilo Windows Aero.
        CrystalThemeKind.AeroCrystal => new CrystalTheme
        {
            Name = "Aero Crystal",
            Fill = Stops((0.0f, 0xDCF3F8FD), (1.0f, 0xD4D7E7F5)),
            Border = Stops((0.0f, 0xE6FFFFFF), (1.0f, 0x4DFFFFFF)),
            Sheen = Stops((0.0f, 0x33FFFFFF), (0.38f, 0x00FFFFFF), (1.0f, 0x00FFFFFF)),
            Foreground = Rgb(0xFF0E2A47),
            Accent = Rgb(0xFF2F7DC4),
            ShadowOpacity = 0.22f,
            IsLight = true
        },

        // Vidro escuro com identidade roxa/violeta.
        CrystalThemeKind.PurpleCrystal => new CrystalTheme
        {
            Name = "Purple Crystal",
            Fill = Stops((0.0f, 0xDE2C1A4E), (1.0f, 0xE6150B2C)),
            Border = Stops((0.0f, 0x709A7BF0), (1.0f, 0x146A4BC8)),
            Sheen = Stops((0.0f, 0x1CFFFFFF), (0.38f, 0x00FFFFFF), (1.0f, 0x00FFFFFF)),
            Foreground = Rgb(0xFFF4EFFF),
            Accent = Rgb(0xFFB59CFF)
        },

        // Vidro fumê preto/grafite, minimalista.
        CrystalThemeKind.BlackCrystal => new CrystalTheme
        {
            Name = "Black Crystal",
            Fill = Stops((0.0f, 0xE21E1E22), (1.0f, 0xEA0C0C0F)),
            Border = Stops((0.0f, 0x3DFFFFFF), (1.0f, 0x0FFFFFFF)),
            Sheen = Stops((0.0f, 0x17FFFFFF), (0.38f, 0x00FFFFFF), (1.0f, 0x00FFFFFF)),
            Foreground = Rgb(0xFFF5F5F7),
            Accent = Rgb(0xFFFFA94D)
        },

        // Preto puro e opaco, como um notch: some junto da borda da tela.
        CrystalThemeKind.Midnight => new CrystalTheme
        {
            Name = "Meia-noite",
            Fill = Stops((0.0f, 0xFF000000), (1.0f, 0xFF000000)),
            Border = Stops((0.0f, 0x00FFFFFF), (0.6f, 0x00FFFFFF), (1.0f, 0x14FFFFFF)),
            Sheen = Stops((0.0f, 0x00FFFFFF), (1.0f, 0x00FFFFFF)),
            Foreground = Rgb(0xFFF5F5F7),
            Accent = Rgb(0xFF3D8BFF),
            ShadowOpacity = 0.5f
        },

        _ => Create(CrystalThemeKind.Midnight)
    };

    /// <summary>Tema escolhido + ajustes do usuário (opacidade do fundo, cor de destaque, sombra).</summary>
    public static CrystalTheme Create(WidgetSettings settings)
    {
        var theme = Create(settings.Theme);
        var opacity = Math.Clamp(settings.BackgroundOpacity, 0.2, 1.0);

        return theme with
        {
            Fill = theme.Fill.Select(s => s with { Color = Scale(s.Color, opacity) }).ToArray(),
            Accent = AccentColor(settings.Accent) ?? theme.Accent,
            ShadowOpacity = settings.ShowShadow ? theme.ShadowOpacity : 0f
        };
    }

    public static Color? AccentColor(AccentChoice choice) => choice switch
    {
        AccentChoice.Blue => Rgb(0xFF3D8BFF),
        AccentChoice.Purple => Rgb(0xFFA78BFA),
        AccentChoice.Green => Rgb(0xFF3DD68C),
        AccentChoice.Orange => Rgb(0xFFFFA94D),
        AccentChoice.Pink => Rgb(0xFFFF6B9A),
        AccentChoice.Red => Rgb(0xFFFF5A5F),
        AccentChoice.White => Rgb(0xFFF5F5F7),
        _ => null
    };

    private static Color Scale(Color color, double opacity)
        => Color.FromArgb((byte)Math.Round(color.A * opacity), color.R, color.G, color.B);

    private static Color Rgb(uint argb) => Color.FromArgb(
        (byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    private static GradientStopDef[] Stops(params (float Offset, uint Argb)[] stops)
        => stops.Select(s => new GradientStopDef(s.Offset, Rgb(s.Argb))).ToArray();
}
