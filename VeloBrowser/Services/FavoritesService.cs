using VeloBrowser.Models;

namespace VeloBrowser.Services;

public sealed record GlassSwatch(
    string Id,
    string Name,
    string TintStartRgba,
    string TintEndRgba,
    string OrbColorHex,
    string BorderRgba
);

public static class FavoritesService
{
    public static IReadOnlyList<GlassSwatch> Swatches { get; } =
    [
        new("vermilion", "Vermilion", "rgba(242, 78, 30, 0.72)", "rgba(251, 113, 133, 0.44)", "#F24E1E", "rgba(255, 220, 205, 0.68)"),
        new("emerald", "Emerald", "rgba(29, 158, 74, 0.70)", "rgba(13, 148, 136, 0.44)", "#1D9E4A", "rgba(209, 250, 229, 0.65)"),
        new("espresso", "Obsidian", "rgba(28, 18, 14, 0.74)", "rgba(68, 42, 30, 0.50)", "#78350F", "rgba(244, 243, 238, 0.42)"),
        new("amber", "Amber", "rgba(217, 119, 6, 0.70)", "rgba(168, 88, 40, 0.46)", "#F59E0B", "rgba(254, 243, 199, 0.66)"),
        new("indigo", "Indigo", "rgba(79, 70, 229, 0.70)", "rgba(14, 165, 233, 0.44)", "#6366F1", "rgba(224, 231, 255, 0.66)"),
        new("rose", "Crimson", "rgba(225, 29, 72, 0.70)", "rgba(190, 24, 93, 0.46)", "#FB7185", "rgba(255, 228, 230, 0.66)")
    ];

    public static GlassSwatch ResolveSwatch(string? id)
    {
        foreach (var s in Swatches)
        {
            if (string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }
        }

        return Swatches[0];
    }

    public static List<FavoriteLink> CreateDefaultFavorites() =>
    [
        new("fav-ddg", "DuckDuckGo", "https://duckduckgo.com", "SEARCH", "vermilion"),
        new("fav-gh", "GitHub", "https://github.com", "CODE", "emerald"),
        new("fav-wiki", "Wikipedia", "https://en.wikipedia.org", "INDEX", "espresso"),
        new("fav-trace", "DNS Trace", "https://1.1.1.1/cdn-cgi/trace", "NETWORK", "amber")
    ];

    public static IReadOnlyList<FavoriteLink> EnsureFavoritesInitialized(BrowserSettings settings)
    {
        settings.Favorites ??= CreateDefaultFavorites();
        return settings.Favorites;
    }

    public static bool TryNormalizeFavoriteUrl(string? rawUrl, out string normalizedUrl, out string error)
    {
        normalizedUrl = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            error = "Website URL is required.";
            return false;
        }

        var trimmed = rawUrl.Trim();
        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = "https://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host))
        {
            error = "Enter a valid http:// or https:// website URL.";
            return false;
        }

        normalizedUrl = uri.AbsoluteUri;
        return true;
    }

    public static bool TryAddFavorite(
        BrowserSettings settings,
        string? title,
        string? rawUrl,
        string? tag,
        string? glassColorId,
        out FavoriteLink? created,
        out string error)
    {
        created = null;
        EnsureFavoritesInitialized(settings);

        if (!TryNormalizeFavoriteUrl(rawUrl, out var normalizedUrl, out error))
        {
            return false;
        }

        var cleanTitle = string.IsNullOrWhiteSpace(title)
            ? new Uri(normalizedUrl).Host
            : title.Trim();
        var cleanTag = string.IsNullOrWhiteSpace(tag) ? "LINK" : tag.Trim().ToUpperInvariant();
        var cleanSwatch = ResolveSwatch(glassColorId).Id;

        created = new FavoriteLink(
            Id: "fav-" + Guid.NewGuid().ToString("N")[..8],
            Title: cleanTitle,
            Url: normalizedUrl,
            Tag: cleanTag,
            GlassColorId: cleanSwatch);

        settings.Favorites!.Add(created);
        return true;
    }

    public static bool TryUpdateFavorite(
        BrowserSettings settings,
        string? id,
        string? title,
        string? rawUrl,
        string? tag,
        string? glassColorId,
        out string error)
    {
        error = string.Empty;
        EnsureFavoritesInitialized(settings);

        if (string.IsNullOrWhiteSpace(id))
        {
            error = "Favorite ID missing.";
            return false;
        }

        var idx = settings.Favorites!.FindIndex(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            error = "Favorite not found.";
            return false;
        }

        if (!TryNormalizeFavoriteUrl(rawUrl, out var normalizedUrl, out error))
        {
            return false;
        }

        var cleanTitle = string.IsNullOrWhiteSpace(title)
            ? new Uri(normalizedUrl).Host
            : title.Trim();
        var cleanTag = string.IsNullOrWhiteSpace(tag) ? "LINK" : tag.Trim().ToUpperInvariant();
        var cleanSwatch = ResolveSwatch(glassColorId).Id;

        settings.Favorites[idx] = settings.Favorites[idx] with
        {
            Title = cleanTitle,
            Url = normalizedUrl,
            Tag = cleanTag,
            GlassColorId = cleanSwatch
        };

        return true;
    }

    public static bool RemoveFavorite(BrowserSettings settings, string? id)
    {
        EnsureFavoritesInitialized(settings);
        if (string.IsNullOrWhiteSpace(id)) return false;
        var removed = settings.Favorites!.RemoveAll(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));
        return removed > 0;
    }

    public static void ResetDefaults(BrowserSettings settings)
    {
        settings.Favorites = CreateDefaultFavorites();
    }
}
