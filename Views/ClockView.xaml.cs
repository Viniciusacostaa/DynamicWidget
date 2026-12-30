using System.Numerics;
using DynamicWidget.Animations;
using DynamicWidget.Helpers;
using DynamicWidget.Models;
using DynamicWidget.Services;
using DynamicWidget.Themes;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace DynamicWidget.Views;

/// <summary>
/// Relógio digital ou analógico, ambos alimentados pelo mesmo <see cref="ClockService"/> (horário de Brasília).
/// Hora e minuto são atualizados uma vez por minuto; o ponteiro dos segundos é uma animação linear do
/// compositor (sem timer) que só roda enquanto o relógio está visível.
/// </summary>
public sealed partial class ClockView : UserControl
{
    private readonly Visual _hourVisual;
    private readonly Visual _minuteVisual;
    private readonly Visual _secondVisual;
    private readonly List<Rectangle> _ticks = new();

    private ClockService? _clock;
    private ClockFormat _format = ClockFormat.Digital;
    private bool _running;

    public ClockView()
    {
        InitializeComponent();

        _hourVisual = ElementCompositionPreview.GetElementVisual(HourHand);
        _minuteVisual = ElementCompositionPreview.GetElementVisual(MinuteHand);
        _secondVisual = ElementCompositionPreview.GetElementVisual(SecondHand);
        foreach (var visual in new[] { _hourVisual, _minuteVisual, _secondVisual })
        {
            visual.CenterPoint = new Vector3(50, 50, 0); // gira em torno do centro do mostrador
        }

        BuildTicks();
    }

    public double DigitalFontSize
    {
        get => DigitalText.FontSize;
        set => DigitalText.FontSize = value;
    }

    public void Initialize(ClockService clock)
    {
        _clock = clock;
        clock.MinuteChanged += (_, _) => Refresh();
        Refresh();
    }

    public void ApplyFormat(ClockFormat format)
    {
        _format = format;
        DigitalText.Visibility = format == ClockFormat.Digital ? Visibility.Visible : Visibility.Collapsed;
        AnalogBox.Visibility = format == ClockFormat.Analog ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    public void ApplyTheme(CrystalTheme theme)
    {
        var foreground = UiHelpers.Brush(theme.Foreground);
        DigitalText.Foreground = foreground;

        Face.Stroke = UiHelpers.Brush(theme.Foreground, 0.35);
        foreach (var tick in _ticks) tick.Fill = UiHelpers.Brush(theme.Foreground, 0.55);

        HourBar.Fill = foreground;
        MinuteBar.Fill = foreground;
        SecondBar.Fill = UiHelpers.Brush(theme.Accent);
        Hub.Fill = UiHelpers.Brush(theme.Accent);
    }

    /// <summary>
    /// Fade de inatividade do relógio (mesma curva e duração do restante do widget). Anima o conteúdo interno,
    /// que é independente do fade de entrada/saída da view, então os dois efeitos se somam sem conflito.
    /// </summary>
    public void SetDimmed(bool dimmed, float dimOpacity)
    {
        var duration = TimeSpan.FromMilliseconds(dimmed ? 700 : 150);
        foreach (var element in new FrameworkElement[] { DigitalText, AnalogBox })
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            visual.StartAnimation("Opacity", CapsuleMotion.Fade(visual.Compositor, dimmed ? dimOpacity : 1f, duration, TimeSpan.Zero));
        }
    }

    /// <summary>Liga/desliga o ponteiro dos segundos (só precisa girar quando o relógio está visível).</summary>
    public void SetRunning(bool running)
    {
        _running = running;
        UpdateSecondHand();
    }

    private void Refresh()
    {
        if (_clock is null) return;

        var now = _clock.Now;
        DigitalText.Text = now.ToString("HH:mm");

        _hourVisual.RotationAngleInDegrees = (float)((now.Hour % 12 + now.Minute / 60.0) * 30);
        _minuteVisual.RotationAngleInDegrees = (float)(now.Minute * 6);

        UpdateSecondHand(); // a cada minuto, realinha o ponteiro dos segundos com o horário real
    }

    private void UpdateSecondHand()
    {
        _secondVisual.StopAnimation("RotationAngleInDegrees");

        // O ponteiro dos segundos só existe (e só custa GPU) enquanto o relógio analógico está visível e ativo.
        var showSeconds = _clock is not null && _running && _format == ClockFormat.Analog;
        SecondHand.Visibility = showSeconds ? Visibility.Visible : Visibility.Collapsed;
        if (!showSeconds) return;

        var clock = _clock!;

        var now = clock.Now;
        var start = (float)((now.Second + now.Millisecond / 1000.0) * 6);

        var compositor = _secondVisual.Compositor;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, start);
        animation.InsertKeyFrame(1f, start + 360f, compositor.CreateLinearEasingFunction());
        animation.Duration = TimeSpan.FromSeconds(60);
        animation.IterationBehavior = AnimationIterationBehavior.Forever;
        _secondVisual.StartAnimation("RotationAngleInDegrees", animation);
    }

    private void BuildTicks()
    {
        for (var i = 0; i < 12; i++)
        {
            var major = i % 3 == 0;
            var tick = new Rectangle
            {
                Width = major ? 2.5 : 1.5,
                Height = major ? 7 : 4,
                RadiusX = 1,
                RadiusY = 1,
                Margin = new Thickness(0, 5, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top
            };
            _ticks.Add(tick);

            var holder = new Grid
            {
                Width = 100,
                Height = 100,
                RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
                RenderTransform = new RotateTransform { Angle = i * 30 }
            };
            holder.Children.Add(tick);
            Ticks.Children.Add(holder);
        }
    }
}
