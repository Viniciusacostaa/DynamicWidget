using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace DynamicWidget.Helpers;

internal static class UiHelpers
{
    public static SolidColorBrush Brush(Color color) => new(color);

    public static SolidColorBrush Brush(Color color, double opacity) => new(WithOpacity(color, opacity));

    public static Color WithOpacity(Color color, double opacity)
        => Color.FromArgb((byte)Math.Round(color.A * opacity), color.R, color.G, color.B);

    /// <summary>Gradiente vertical (topo → base) a partir das paradas de um tema; <paramref name="alpha"/> força a opacidade.</summary>
    public static LinearGradientBrush VerticalGradient(DynamicWidget.Themes.GradientStopDef[] stops, double? alpha = null)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0),
            EndPoint = new Windows.Foundation.Point(0, 1)
        };

        foreach (var stop in stops)
        {
            var color = alpha is { } a
                ? Color.FromArgb((byte)Math.Round(255 * a), stop.Color.R, stop.Color.G, stop.Color.B)
                : stop.Color;
            brush.GradientStops.Add(new GradientStop { Offset = stop.Offset, Color = color });
        }

        return brush;
    }

    public static ImageBrush CoverBrush(ImageSource source) => new() { ImageSource = source, Stretch = Stretch.UniformToFill };
}
