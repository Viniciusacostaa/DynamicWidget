using DynamicWidget.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace DynamicWidget;

public partial class App : Application
{
    private const string InstanceName = @"Local\DynamicWidget.Instance";
    private const string OpenSettingsName = @"Local\DynamicWidget.OpenSettings";

    private MainWindow? _window;
    private Mutex? _instance;
    private EventWaitHandle? _openSettings;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Uma instância só: abrir o app de novo abre as configurações do widget que já está rodando
        // (antes, duas cápsulas ficavam empilhadas no topo da tela).
        _instance = new Mutex(true, InstanceName, out var isFirst);
        if (!isFirst)
        {
            try
            {
                Helpers.NativeMethods.AllowSetForegroundWindow(Helpers.NativeMethods.AsfwAny);
                using var signal = EventWaitHandle.OpenExisting(OpenSettingsName);
                signal.Set();
            }
            catch
            {
                // A outra instância ainda está iniciando: só sai.
            }

            Environment.Exit(0);
            return;
        }

        // Os serviços usam DispatcherTimer/DispatcherQueue: precisam nascer na thread de UI.
        var dispatcher = DispatcherQueue.GetForCurrentThread();
        var settings = new SettingsService();
        settings.Load();

        var clock = new ClockService();
        var media = new MediaService(dispatcher);

        _window = new MainWindow(settings, clock, media);
        _window.Activate();

        // Espera o sinal de outra instância sem ocupar thread (o pool só acorda quando o evento dispara).
        _openSettings = new EventWaitHandle(false, EventResetMode.AutoReset, OpenSettingsName);
        ThreadPool.RegisterWaitForSingleObject(_openSettings,
            (_, _) => dispatcher.TryEnqueue(() => _window?.OpenSettings()),
            null, Timeout.Infinite, executeOnlyOnce: false);

        media.Start();
    }
}
