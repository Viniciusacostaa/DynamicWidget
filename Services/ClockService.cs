using Microsoft.UI.Xaml;

namespace DynamicWidget.Services;

/// <summary>
/// Fonte única de horário para o relógio digital e o analógico: sempre America/Sao_Paulo,
/// independente do fuso do computador. Usa a base de fusos do sistema (sem UTC-3 fixo).
/// Um único timer de disparo único acorda no início de cada minuto; não há polling.
/// </summary>
public sealed class ClockService
{
    private readonly TimeZoneInfo _zone = ResolveZone();
    private readonly DispatcherTimer _timer = new();

    public event EventHandler? MinuteChanged;

    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _zone);

    public ClockService()
    {
        _timer.Tick += (_, _) =>
        {
            ScheduleNext();
            MinuteChanged?.Invoke(this, EventArgs.Empty);
        };
        ScheduleNext();
    }

    private void ScheduleNext()
    {
        _timer.Stop();
        var now = Now;
        var msToNextMinute = 60_000 - (now.Second * 1000 + now.Millisecond);
        _timer.Interval = TimeSpan.FromMilliseconds(msToNextMinute + 30);
        _timer.Start();
    }

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "America/Sao_Paulo", "E. South America Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        // Só chega aqui se o Windows não tiver nenhum dos dois identificadores.
        return TimeZoneInfo.Local;
    }
}
