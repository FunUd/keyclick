using System.Text.Json;

namespace KeyClick.Core.Configuration;

/// <summary>
/// Abstraction for loading and persisting KeyClick settings.
/// </summary>
public interface ISettingsStore
{
    string SettingsFilePath { get; }
    SettingsLoadResult Load();
    void Save(AppSettings settings);
}

/// <summary>
/// Result of loading settings from disk, including recovery diagnostics.
/// </summary>
public sealed record SettingsLoadResult(
    AppSettings Settings,
    bool CreatedDefaultFile,
    bool RecoveredFromCorruption,
    IReadOnlyList<string> Warnings);

/// <summary>
/// JSON-backed implementation of <see cref="ISettingsStore"/> using <see cref="System.Text.Json"/>.
/// </summary>
public sealed class SettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public SettingsStore(string? settingsFilePath = null)
    {
        SettingsFilePath = string.IsNullOrWhiteSpace(settingsFilePath)
            ? GetDefaultSettingsPath()
            : settingsFilePath;
    }

    public string SettingsFilePath { get; }

    public static string GetDefaultSettingsPath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "KeyClick", "settings.json");
    }

    public SettingsLoadResult Load()
    {
        if (!File.Exists(SettingsFilePath))
        {
            AppSettings defaults = new();
            Save(defaults);
            return new SettingsLoadResult(defaults, CreatedDefaultFile: true, RecoveredFromCorruption: false, []);
        }

        try
        {
            string json = File.ReadAllText(SettingsFilePath);
            AppSettings? parsed = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
            (AppSettings sanitized, IReadOnlyList<string> warnings) = SettingsValidator.ValidateAndNormalize(parsed);
            return new SettingsLoadResult(sanitized, CreatedDefaultFile: false, RecoveredFromCorruption: false, warnings);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            AppSettings defaults = new();
            return new SettingsLoadResult(
                defaults,
                CreatedDefaultFile: false,
                RecoveredFromCorruption: true,
                [$"Failed to read settings file ({ex.GetType().Name}); using defaults."]);
        }
    }

    public void Save(AppSettings settings)
    {
        (AppSettings sanitized, _) = SettingsValidator.ValidateAndNormalize(settings);
        string? directory = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(sanitized, SerializerOptions);
        File.WriteAllText(SettingsFilePath, json);
    }
}
