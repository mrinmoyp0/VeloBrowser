using System.Text.Json;
using VeloBrowser.Models;
using VeloBrowser.Services;

namespace VeloBrowser.Tests;

public sealed class FavoritesServiceTests
{
    [Fact]
    public void EnsureFavoritesInitialized_NullSeedsDefaults_EmptyRemainsEmpty()
    {
        var fresh = new BrowserSettings { Favorites = null };
        var seeded = FavoritesService.EnsureFavoritesInitialized(fresh);
        Assert.Equal(4, seeded.Count);
        Assert.Contains(seeded, static f => f.Title == "DuckDuckGo");

        var cleared = new BrowserSettings { Favorites = [] };
        var afterClear = FavoritesService.EnsureFavoritesInitialized(cleared);
        Assert.Empty(afterClear);
    }

    [Theory]
    [InlineData("example.com", true, "https://example.com/")]
    [InlineData("http://localhost:8080/app", true, "http://localhost:8080/app")]
    [InlineData("https://github.com/mrinmoyp0", true, "https://github.com/mrinmoyp0")]
    [InlineData("", false, "")]
    [InlineData("javascript:alert(1)", false, "")]
    [InlineData("ftp://files.example.org", false, "")]
    public void TryNormalizeFavoriteUrl_ValidatesAndNormalizesHttpUrls(
        string input,
        bool expectedOk,
        string expectedNormalized)
    {
        var ok = FavoritesService.TryNormalizeFavoriteUrl(input, out var normalized, out var error);
        Assert.Equal(expectedOk, ok);
        if (expectedOk)
        {
            Assert.Equal(expectedNormalized, normalized);
            Assert.Equal(string.Empty, error);
        }
        else
        {
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }

    [Fact]
    public void CrudWorkflow_AddsUpdatesRemovesAndResetsFavorites()
    {
        var settings = new BrowserSettings();
        Assert.True(FavoritesService.TryAddFavorite(
            settings,
            "Kagi",
            "kagi.com",
            "search",
            "indigo",
            out var created,
            out var addErr));
        Assert.NotNull(created);
        Assert.Equal(string.Empty, addErr);
        Assert.Equal(5, settings.Favorites!.Count);
        Assert.Equal("SEARCH", created!.Tag);
        Assert.Equal("indigo", created.GlassColorId);
        Assert.Equal("https://kagi.com/", created.Url);

        Assert.True(FavoritesService.TryUpdateFavorite(
            settings,
            created.Id,
            "Kagi Search",
            "https://kagi.com/settings",
            "engine",
            "emerald",
            out var updateErr));
        Assert.Equal(string.Empty, updateErr);
        var updated = settings.Favorites.Single(f => f.Id == created.Id);
        Assert.Equal("Kagi Search", updated.Title);
        Assert.Equal("https://kagi.com/settings", updated.Url);
        Assert.Equal("ENGINE", updated.Tag);
        Assert.Equal("emerald", updated.GlassColorId);

        Assert.True(FavoritesService.RemoveFavorite(settings, created.Id));
        Assert.DoesNotContain(settings.Favorites, f => f.Id == created.Id);
        Assert.Equal(4, settings.Favorites.Count);

        // Removing all leaves empty list preserved, then ResetDefaults restores 4 defaults
        foreach (var id in settings.Favorites.Select(f => f.Id).ToList())
        {
            Assert.True(FavoritesService.RemoveFavorite(settings, id));
        }
        Assert.Empty(FavoritesService.EnsureFavoritesInitialized(settings));

        FavoritesService.ResetDefaults(settings);
        Assert.Equal(4, settings.Favorites.Count);
    }

    [Fact]
    public void BrowserSettings_JsonRoundtripPreservesNullVsEmptyFavorites()
    {
        var emptySettings = new BrowserSettings { Favorites = [] };
        var json = JsonSerializer.Serialize(emptySettings);
        var loaded = JsonSerializer.Deserialize<BrowserSettings>(json);
        Assert.NotNull(loaded);
        Assert.NotNull(loaded!.Favorites);
        Assert.Empty(loaded.Favorites);

        var cloned = emptySettings.Clone();
        Assert.NotNull(cloned.Favorites);
        Assert.Empty(cloned.Favorites);
        Assert.NotSame(emptySettings.Favorites, cloned.Favorites);
    }
}
