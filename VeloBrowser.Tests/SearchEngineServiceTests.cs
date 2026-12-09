using VeloBrowser.Models;
using VeloBrowser.Services;

namespace VeloBrowser.Tests;

public sealed class SearchEngineServiceTests
{
    [Fact]
    public void ResolveInputToUrl_EmptyReturnsNewTab()
    {
        var settings = new BrowserSettings();
        Assert.Equal("velo://newtab", SearchEngineService.ResolveInputToUrl("   ", settings));
    }

    [Fact]
    public void ResolveInputToUrl_ExplicitHttpsUrlPreserved()
    {
        var settings = new BrowserSettings();
        Assert.Equal("https://example.org/docs?a=1", SearchEngineService.ResolveInputToUrl("https://example.org/docs?a=1", settings));
    }

    [Fact]
    public void ResolveInputToUrl_DomainWithoutSchemeAssumesHttps()
    {
        var settings = new BrowserSettings();
        Assert.Equal("https://github.com/dotnet", SearchEngineService.ResolveInputToUrl("github.com/dotnet", settings));
    }

    [Fact]
    public void ResolveInputToUrl_LocalhostAndIpv4UseHttp()
    {
        var settings = new BrowserSettings();
        Assert.Equal("http://localhost:5173/", SearchEngineService.ResolveInputToUrl("localhost:5173", settings));
        Assert.Equal("http://127.0.0.1:8080/api", SearchEngineService.ResolveInputToUrl("127.0.0.1:8080/api", settings));
    }

    [Fact]
    public void ResolveInputToUrl_PlainQueryUsesSelectedEngine()
    {
        var settings = new BrowserSettings { SelectedSearchEngineId = "brave" };
        var result = SearchEngineService.ResolveInputToUrl("low memory browser wpf", settings);
        Assert.Equal("https://search.brave.com/search?q=low%20memory%20browser%20wpf", result);
    }

    [Fact]
    public void ResolveInputToUrl_KeywordBangOverridesEngine()
    {
        var settings = new BrowserSettings { SelectedSearchEngineId = "duckduckgo" };
        var result = SearchEngineService.ResolveInputToUrl("@g c# frozen set", settings);
        Assert.Equal("https://www.google.com/search?q=c%23%20frozen%20set", result);
    }

    [Fact]
    public void TryValidateCustomEngineTemplate_RejectsInvalidAndAcceptsValid()
    {
        Assert.False(SearchEngineService.TryValidateCustomEngineTemplate("", "https://x.com/?q={query}", out _));
        Assert.False(SearchEngineService.TryValidateCustomEngineTemplate("Test", "https://x.com/search", out _));
        Assert.False(SearchEngineService.TryValidateCustomEngineTemplate("Test", "ftp://x.com/?q=%s", out _));
        Assert.True(SearchEngineService.TryValidateCustomEngineTemplate("Kagi", "https://kagi.com/search?q=%s", out _));
    }
}
