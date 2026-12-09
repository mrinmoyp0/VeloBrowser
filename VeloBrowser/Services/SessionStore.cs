using System.IO;
using System.Text.Json;
using VeloBrowser.Models;

namespace VeloBrowser.Services;

public sealed record SavedTabEntry(string Url, string Title);

public sealed record SavedSessionState(List<SavedTabEntry> Tabs, int ActiveIndex);

public static class SessionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static void SaveNormalTabs(IEnumerable<BrowserTabItem> tabs, int activeTabIndex, string? filePath = null)
    {
        var path = filePath ?? SettingsStore.SessionFilePath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var normalEntries = new List<SavedTabEntry>();
        var adjustedActiveIndex = 0;
        var rawIndex = 0;

        foreach (var tab in tabs)
        {
            if (!tab.IsIncognito)
            {
                if (rawIndex == activeTabIndex)
                {
                    adjustedActiveIndex = normalEntries.Count;
                }

                var url = string.IsNullOrWhiteSpace(tab.Url) ? "velo://newtab" : tab.Url;
                normalEntries.Add(new SavedTabEntry(url, tab.Title));
            }

            rawIndex++;
        }

        if (normalEntries.Count == 0)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        var state = new SavedSessionState(normalEntries, Math.Clamp(adjustedActiveIndex, 0, normalEntries.Count - 1));
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(state, JsonOptions));
        File.Move(tempPath, path, overwrite: true);
    }

    public static SavedSessionState Load(string? filePath = null)
    {
        var path = filePath ?? SettingsStore.SessionFilePath;
        if (!File.Exists(path))
        {
            return new SavedSessionState([], 0);
        }

        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<SavedSessionState>(json, JsonOptions);
            return parsed ?? new SavedSessionState([], 0);
        }
        catch
        {
            return new SavedSessionState([], 0);
        }
    }
}
