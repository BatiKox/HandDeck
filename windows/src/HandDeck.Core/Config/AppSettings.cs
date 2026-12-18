using System.Text.Json;
using HandDeck.Core.Protocol;

namespace HandDeck.Core.Config;

public sealed class AppSettings
{
    /// <summary>Stały, publiczny identyfikator tej instalacji (nie jest sekretem).</summary>
    public string ServerId { get; set; } = Guid.NewGuid().ToString("N");
    public int Port { get; set; } = ProtocolConstants.DefaultPort;
    public string ComputerName { get; set; } = Environment.MachineName;
    /// <summary>"auto", "pl" lub "en".</summary>
    public string Language { get; set; } = "auto";
    /// <summary>"dark" lub "light".</summary>
    public int AccentIndex { get; set; }
    public string Theme { get; set; } = "dark";
    public bool AutoStart { get; set; }
    public bool StartHidden { get; set; }
    /// <summary>"hide" (domyślnie – działa w tle) lub "exit".</summary>
    public string CloseBehavior { get; set; } = "hide";
    public int StatsIntervalMs { get; set; } = 1000;
    public bool DiscoveryEnabled { get; set; } = true;
    /// <summary>
    /// Rozszerzone czujniki (temperatura/taktowanie/moc CPU): osobny pomocniczy proces z uprawnieniami administratora,
    /// uruchamiany po zgodzie UAC. Główna aplikacja zawsze działa bez uprawnień administratora.
    /// </summary>
    public bool ElevatedSensors { get; set; }
    /// <summary>Wyłącznik awaryjny: gdy false, żadne makro nie jest wykonywane na żądanie urządzeń.</summary>
    public bool MacrosEnabled { get; set; } = true;

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(ServerId) || ServerId.Length > 64) ServerId = Guid.NewGuid().ToString("N");
        if (Port is < 1024 or > 65535) Port = ProtocolConstants.DefaultPort;
        StatsIntervalMs = Math.Clamp(StatsIntervalMs, 250, 10_000);
        if (Language is not ("auto" or "pl" or "en")) Language = "auto";
        if (AccentIndex is < 0 or > 5) AccentIndex = 0;
        if (Theme is not ("dark" or "light" or "system")) Theme = "dark";
        if (CloseBehavior is not ("hide" or "exit")) CloseBehavior = "hide";
        if (string.IsNullOrWhiteSpace(ComputerName) || ComputerName.Length > 64) ComputerName = Environment.MachineName;
    }
}

public sealed class SettingsStore(string path)
{
    public AppSettings Load()
    {
        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json.Options) ?? new AppSettings();
                s.Normalize();
                return s;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException) { /* użyj domyślnych */ }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        settings.Normalize();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, new JsonSerializerOptions(Json.Options) { WriteIndented = true }));
        File.Move(tmp, path, true);
    }
}
