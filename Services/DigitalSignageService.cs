using System.Text.Json;
using RockolaNeon.Models;

namespace RockolaNeon.Services;

static class DigitalSignageService
{
    static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png"];
    static readonly string[] VideoExtensions = [".mp4"];
    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RockolaNeon", "digital-signage.json");

    public static DigitalSignageSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return DigitalSignageSettings.Default;
            var settings = JsonSerializer.Deserialize<DigitalSignageSettings>(
                File.ReadAllText(SettingsPath));
            if (settings == null || string.IsNullOrWhiteSpace(settings.ContentFolder))
                return DigitalSignageSettings.Default;
            return settings with
            {
                RotationSeconds = Math.Clamp(settings.RotationSeconds, 5, 60),
                ContentFolder = Path.GetFullPath(settings.ContentFolder)
            };
        }
        catch
        {
            return DigitalSignageSettings.Default;
        }
    }

    public static void SaveSettings(DigitalSignageSettings settings)
    {
        var normalized = settings with
        {
            RotationSeconds = Math.Clamp(settings.RotationSeconds, 5, 60),
            ContentFolder = Path.GetFullPath(settings.ContentFolder.Trim())
        };
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        Directory.CreateDirectory(normalized.ContentFolder);
        var temp = SettingsPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(normalized, JsonOptions));
        File.Move(temp, SettingsPath, true);
    }

    public static string[] GetContentFiles(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            return [];
        try
        {
            return Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                .Where(path => ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) ||
                               VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    public static bool IsVideo(string path) =>
        VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static int CountVideos(string folder) =>
        GetContentFiles(folder).Count(IsVideo);

    public static string[] GetImages(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            return [];
        try
        {
            return Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                .Where(path => ImageExtensions.Contains(Path.GetExtension(path),
                    StringComparer.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }
}