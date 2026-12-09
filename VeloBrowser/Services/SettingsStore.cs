using System.IO;
using System.Text.Json;
using VeloBrowser.Models;

namespace VeloBrowser.Services;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string AppDataRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VeloBrowser");

    public static string SettingsFilePath => Path.Combine(AppDataRoot, "settings.json");
    public static string CustomBlocklistPath => Path.Combine(AppDataRoot, "custom-blocklist.txt");
    public static string CommunityBlocklistPath => Path.Combine(AppDataRoot, "community-blocklist.txt");
    public static string SessionFilePath => Path.Combine(AppDataRoot, "session.json");
    public static string WebViewUserDataFolder => Path.Combine(AppDataRoot, "WebView2Data");

    public static string GetDefaultDownloadDirectory()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var downloads = Path.Combine(userProfile, "Downloads");
        return Directory.Exists(downloads)
            ? downloads
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    public static BrowserSettings Load(string? filePath = null)
    {
        var path = filePath ?? SettingsFilePath;
        BrowserSettings? loaded = null;

        if (File.Exists(path))
        {
            try
            {
                var json = File.ReadAllText(path);
                loaded = JsonSerializer.Deserialize<BrowserSettings>(json, JsonOptions);
            }
            catch
            {
                loaded = null;
            }
        }

        loaded ??= new BrowserSettings();
        if (string.IsNullOrWhiteSpace(loaded.DownloadDirectory))
        {
            loaded.DownloadDirectory = GetDefaultDownloadDirectory();
        }

        return loaded;
    }

    public static void Save(BrowserSettings settings, string? filePath = null)
    {
        var path = filePath ?? SettingsFilePath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = path + ".tmp";
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, path, overwrite: true);
    }
}
