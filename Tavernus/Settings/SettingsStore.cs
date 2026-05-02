using System.Text.Json;
using Tavernus.Logging;

namespace Tavernus.Settings;

public sealed class SettingsStore
{
    private readonly AppLogger _logger;
    private readonly string _path;
    private readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    public SettingsStore(AppLogger logger)
    {
        _logger = logger;
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tavernus");
        Directory.CreateDirectory(folder);
        _path = Path.Combine(folder, "settings.json");
    }

    public string SettingsPath => _path;

    public AppSettings Load()
    {
        try
        {
            var settings = File.Exists(_path)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), _options) ?? new AppSettings()
                : new AppSettings();
            ApplyMigrationDefaults(settings);
            return settings;
        }
        catch (Exception ex)
        {
            _logger.Error("Settings load failed; using defaults.", ex);
            return new AppSettings();
        }
    }

    private static void ApplyMigrationDefaults(AppSettings settings)
    {
        if (settings.LeftElbowBendMultiplier == 0)
        {
            settings.LeftElbowBendMultiplier = 1.65;
        }

        if (settings.RightElbowBendMultiplier == 0)
        {
            settings.RightElbowBendMultiplier = 1.65;
        }

        if (settings.LeftForearmRotationMultiplier == 0)
        {
            settings.LeftForearmRotationMultiplier = 1.25;
        }

        if (settings.RightForearmRotationMultiplier == 0)
        {
            settings.RightForearmRotationMultiplier = 1.25;
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(settings, _options));
        }
        catch (Exception ex)
        {
            _logger.Error("Settings save failed.", ex);
        }
    }
}
