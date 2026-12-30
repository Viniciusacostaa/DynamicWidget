using System.Text.Json;
using System.Text.Json.Serialization;
using DynamicWidget.Models;

namespace DynamicWidget.Services;

/// <summary>Carrega e salva as preferências localmente. Falhas de disco nunca derrubam o aplicativo.</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DynamicWidget",
        "settings.json");

    public WidgetSettings Current { get; private set; } = new();

    /// <summary>Disparado na thread de UI depois de cada alteração salva.</summary>
    public event EventHandler? Changed;

    public void Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                Current = JsonSerializer.Deserialize<WidgetSettings>(File.ReadAllText(_path), Options) ?? new WidgetSettings();
            }
        }
        catch
        {
            Current = new WidgetSettings(); // arquivo corrompido: volta ao padrão
        }
    }

    // Sliders disparam muitas alterações seguidas: aplica na hora, mas grava no disco só quando param.
    private Microsoft.UI.Xaml.DispatcherTimer? _saveTimer;

    public void Update(Action<WidgetSettings> change)
    {
        change(Current);
        ScheduleSave();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Volta tudo ao padrão, mantendo a inicialização com o Windows (que reflete o registro).</summary>
    public void Reset()
    {
        var startup = Current.StartWithWindows;
        Current = new WidgetSettings { StartWithWindows = startup };
        ScheduleSave();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Grava pendências imediatamente (ao sair do app).</summary>
    public void Flush()
    {
        if (_saveTimer is not { IsEnabled: true }) return;
        _saveTimer.Stop();
        Save();
    }

    private void ScheduleSave()
    {
        if (_saveTimer is null)
        {
            _saveTimer = new Microsoft.UI.Xaml.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _saveTimer.Tick += (_, _) =>
            {
                _saveTimer.Stop();
                Save();
            };
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(Current, Options));
        }
        catch
        {
            // Sem permissão de escrita: a escolha vale nesta sessão, mas não persiste.
        }
    }
}
