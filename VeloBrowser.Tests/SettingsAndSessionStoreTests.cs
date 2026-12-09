using System.IO;
using VeloBrowser.Models;
using VeloBrowser.Services;

namespace VeloBrowser.Tests;

public sealed class SettingsAndSessionStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "VeloBrowserTests_" + Guid.NewGuid().ToString("N"));

    public SettingsAndSessionStoreTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void SettingsStore_RoundTripsConfiguration()
    {
        var path = Path.Combine(_tempDir, "settings.json");
        var original = new BrowserSettings
        {
            SelectedSearchEngineId = "startpage",
            DnsMode = DnsMode.SecureDoH,
            DnsProviderId = "adguard",
            AdBlockEnabled = false,
            EcoModeEnabled = true,
            TabSleepTimeoutSeconds = 30,
            ThemeId = "sunset",
            DownloadDirectory = _tempDir
        };

        SettingsStore.Save(original, path);
        var loaded = SettingsStore.Load(path);

        Assert.Equal("startpage", loaded.SelectedSearchEngineId);
        Assert.Equal(DnsMode.SecureDoH, loaded.DnsMode);
        Assert.Equal("adguard", loaded.DnsProviderId);
        Assert.False(loaded.AdBlockEnabled);
        Assert.Equal(30, loaded.TabSleepTimeoutSeconds);
        Assert.Equal("sunset", loaded.ThemeId);
    }

    [Fact]
    public void SessionStore_NeverPersistsIncognitoTabs()
    {
        var path = Path.Combine(_tempDir, "session.json");
        var tabs = new[]
        {
            new BrowserTabItem("https://example.com", isIncognito: false) { Title = "Example" },
            new BrowserTabItem("https://secret.example.org", isIncognito: true) { Title = "Secret" },
            new BrowserTabItem("https://dotnet.microsoft.com", isIncognito: false) { Title = ".NET" }
        };

        SessionStore.SaveNormalTabs(tabs, activeTabIndex: 2, filePath: path);
        var loaded = SessionStore.Load(path);

        Assert.Equal(2, loaded.Tabs.Count);
        Assert.DoesNotContain(loaded.Tabs, t => t.Url.Contains("secret", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, loaded.ActiveIndex);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
