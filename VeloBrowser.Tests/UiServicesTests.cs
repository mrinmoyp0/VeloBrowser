using VeloBrowser.Models;
using VeloBrowser.Services;

namespace VeloBrowser.Tests;

public sealed class UiServicesTests
{
    [Fact]
    public void ThemeService_IncognitoOverridesNormalThemeAndFallsBackToStudioBone()
    {
        var normal = ThemeService.Resolve("studio-vermilion", isIncognito: false);
        Assert.Equal("studio-vermilion", normal.Id);

        var fallback = ThemeService.Resolve("legacy-aurora", isIncognito: false);
        Assert.Equal("studio-bone", fallback.Id);

        var incognito = ThemeService.Resolve("studio-vermilion", isIncognito: true);
        Assert.Equal("incognito", incognito.Id);
        Assert.True(incognito.IsDark);
    }

    [Fact]
    public void StartPageGenerator_IncludesActiveEngineDnsAndIncognitoNotice()
    {
        var settings = new BrowserSettings
        {
            SelectedSearchEngineId = "google",
            DnsMode = DnsMode.SecureDoH,
            DnsProviderId = "quad9",
            AdBlockEnabled = true,
            EnableStartupAnimation = true
        };

        var normalHtml = StartPageGenerator.BuildHtml(settings, isIncognito: false);
        Assert.Contains("SEARCH: GOOGLE", normalHtml);
        Assert.Contains("DOH: QUAD9", normalHtml);
        Assert.Contains("SHIELD: ON", normalHtml);
        Assert.Contains("VELOBROWSER", normalHtml);
        Assert.Contains("<svg", normalHtml);
        Assert.Contains("anim-on", normalHtml);
        Assert.Contains("backdrop-filter: blur(24px)", normalHtml);
        Assert.Contains("id=\"goBtn\"", normalHtml);
        Assert.Contains("id=\"addFavBtn\"", normalHtml);
        Assert.Contains("id=\"resetFavBtn\"", normalHtml);
        Assert.Contains("id=\"favModal\"", normalHtml);
        Assert.Contains("window.__veloSyncFavorites", normalHtml);

        settings.EnableStartupAnimation = false;
        var noAnimHtml = StartPageGenerator.BuildHtml(settings, isIncognito: false);
        Assert.Contains("anim-off", noAnimHtml);

        var incognitoHtml = StartPageGenerator.BuildHtml(settings, isIncognito: true);
        Assert.Contains("PRIVATE", incognitoHtml);
        Assert.Contains("Private incognito session", incognitoHtml);
    }

    [Fact]
    public void DownloadItemModel_FormatsBytesCorrectly()
    {
        Assert.Equal("512 B", DownloadItemModel.FormatBytes(512));
        Assert.Equal("1.5 KB", DownloadItemModel.FormatBytes(1536));
        Assert.Equal("2 MB", DownloadItemModel.FormatBytes(2 * 1024 * 1024));
    }

    [Fact]
    public void ResourceMonitorService_CapturesShellSnapshotWithoutEnvironment()
    {
        var snapshot = ResourceMonitorService.CaptureSnapshot(null);
        Assert.True(snapshot.ShellWorkingSetBytes > 0);
        Assert.True(snapshot.ShellPrivateBytes > 0);
        Assert.Equal(0, snapshot.EngineProcessCount);
    }
}
