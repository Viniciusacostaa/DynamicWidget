using System.Globalization;
using DynamicWidget.Animations;
using DynamicWidget.Helpers;
using DynamicWidget.Models;
using DynamicWidget.Services;
using DynamicWidget.Themes;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;

namespace DynamicWidget.Views;

/// <summary>
/// Calendário compacto (mês e cinco dias, hoje destacado) + relógio. Tudo vem do <see cref="ClockService"/>
/// (horário de Brasília); o calendário só é refeito quando o dia muda.
/// </summary>
public sealed partial class InfoView : UserControl
{
    private static readonly CultureInfo PtBr = new("pt-BR");
    private const int DaysAround = 2; // dois dias antes e dois depois de hoje

    private readonly List<(TextBlock Weekday, TextBlock Number)> _days = new();
    private ClockService? _clock;
    private CrystalTheme? _theme;
    private DateTime _shownDate;

    public InfoView()
    {
        InitializeComponent();

        for (var i = -DaysAround; i <= DaysAround; i++)
        {
            var weekday = new TextBlock { FontSize = 10, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            var number = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            var column = new StackPanel { Width = 26, Spacing = 1 };
            column.Children.Add(weekday);
            column.Children.Add(number);
            DaysPanel.Children.Add(column);
            _days.Add((weekday, number));
        }
    }

    public void Initialize(ClockService clock)
    {
        _clock = clock;
        Clock.Initialize(clock);
        clock.MinuteChanged += (_, _) =>
        {
            if (clock.Now.Date != _shownDate) RefreshCalendar();
        };
        RefreshCalendar();
    }

    public void ApplyFormat(ClockFormat format) => Clock.ApplyFormat(format);

    /// <summary>Mostra/esconde calendário e relógio (só quando as configurações mudam).</summary>
    public void SetSections(bool calendar, bool clock)
    {
        CalendarRow.Visibility = calendar ? Visibility.Visible : Visibility.Collapsed;
        Clock.Visibility = clock ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetRow(Clock, calendar ? 1 : 0);
        Grid.SetRowSpan(Clock, calendar ? 1 : 2);
    }

    public void ApplyTheme(CrystalTheme theme)
    {
        _theme = theme;
        Clock.ApplyTheme(theme);
        MonthText.Foreground = UiHelpers.Brush(theme.Foreground);
        RefreshCalendar();
    }

    public void SetRunning(bool running) => Clock.SetRunning(running && Clock.Visibility == Visibility.Visible);

    public void SetDimmed(bool dimmed, float dimOpacity)
    {
        Clock.SetDimmed(dimmed, dimOpacity);
        var visual = ElementCompositionPreview.GetElementVisual(CalendarRow);
        visual.StartAnimation("Opacity", CapsuleMotion.Fade(visual.Compositor, dimmed ? dimOpacity : 1f,
            TimeSpan.FromMilliseconds(dimmed ? 700 : 150), TimeSpan.Zero));
    }

    private void RefreshCalendar()
    {
        if (_clock is null) return;

        var today = _clock.Now.Date;
        _shownDate = today;

        var month = PtBr.DateTimeFormat.GetAbbreviatedMonthName(today.Month).TrimEnd('.');
        MonthText.Text = char.ToUpper(month[0], PtBr) + month[1..];

        if (_theme is null) return;
        var normal = UiHelpers.Brush(_theme.Foreground, 0.85);
        var faded = UiHelpers.Brush(_theme.Foreground, 0.4);
        var accent = UiHelpers.Brush(_theme.Accent);

        for (var i = 0; i < _days.Count; i++)
        {
            var offset = i - DaysAround;
            var date = today.AddDays(offset);
            var (weekday, number) = _days[i];

            weekday.Text = PtBr.DateTimeFormat.GetAbbreviatedDayName(date.DayOfWeek).TrimEnd('.').ToUpper(PtBr);
            number.Text = date.Day.ToString("00");

            var isToday = offset == 0;
            weekday.Foreground = isToday ? accent : faded;
            weekday.Opacity = isToday ? 1 : 0.0; // só o dia de hoje mostra o nome, como uma etiqueta
            number.Foreground = isToday ? accent : offset < 0 ? faded : normal;
            number.FontSize = isToday ? 20 : 17;
        }
    }
}
