using DynamicWidget.Helpers;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace DynamicWidget.Services;

/// <summary>
/// Posiciona a janela (topo central da área de trabalho do monitor). A API pública usa DIPs;
/// a conversão para pixels físicos usa o DPI da janela. O monitor vem de <see cref="DisplayArea"/>
/// por janela, o que prepara o suporte a vários monitores. A janela tem tamanho fixo.
/// </summary>
public sealed class WindowPlacementService
{
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;

    /// <summary>Distância entre o topo da área de trabalho e a janela, em DIPs.</summary>
    public double TopMargin { get; set; } = 9;

    public WindowPlacementService(AppWindow appWindow, IntPtr hwnd)
    {
        _appWindow = appWindow;
        _hwnd = hwnd;
    }

    public double Scale => NativeMethods.GetDpiForWindow(_hwnd) / 96.0;

    public PointInt32 Position => _appWindow.Position;
    public SizeInt32 Size => _appWindow.Size;

    /// <summary>Define o tamanho da janela e a centraliza no topo.</summary>
    public void SetSize(double widthDip, double heightDip)
    {
        var scale = Scale;

        // Largura par: o centro cai sempre em pixel inteiro.
        var width = (int)Math.Round(widthDip * scale);
        width += width % 2;
        var height = Math.Max(1, (int)Math.Round(heightDip * scale));

        var area = DisplayArea.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(_hwnd), DisplayAreaFallback.Primary);
        var work = area.WorkArea;

        var x = work.X + (work.Width - width) / 2;
        var y = work.Y + (int)Math.Round(TopMargin * scale);

        _appWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }
}
