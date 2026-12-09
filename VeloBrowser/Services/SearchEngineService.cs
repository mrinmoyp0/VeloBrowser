using System.Net;
using VeloBrowser.Models;

namespace VeloBrowser.Services;

public static class SearchEngineService
{
    public static IReadOnlyList<SearchEnginePreset> BuiltInEngines { get; } =
    [
        new("duckduckgo", "DuckDuckGo", "https://duckduckgo.com/?q={query}", "@ddg", "DDG"),
        new("google", "Google", "https://www.google.com/search?q={query}", "@g", "G"),
        new("brave", "Brave Search", "https://search.brave.com/search?q={query}", "@br", "Brave"),
        new("startpage", "Startpage", "https://www.startpage.com/do/search?q={query}", "@sp", "SP"),
        new("bing", "Bing", "https://www.bing.com/search?q={query}", "@b", "Bing"),
        new("qwant", "Qwant", "https://www.qwant.com/?q={query}", "@qw", "Qwant")
    ];

    public static IReadOnlyList<SearchEnginePreset> GetAllEngines(BrowserSettings settings)
    {
        if (settings.CustomSearchEngines.Count == 0)
        {
            return BuiltInEngines;
        }

        var list = new List<SearchEnginePreset>(BuiltInEngines.Count + settings.CustomSearchEngines.Count);
        list.AddRange(BuiltInEngines);
        list.AddRange(settings.CustomSearchEngines);
        return list;
    }

    public static SearchEnginePreset ResolveSelectedEngine(BrowserSettings settings)
    {
        var all = GetAllEngines(settings);
        foreach (var engine in all)
        {
            if (string.Equals(engine.Id, settings.SelectedSearchEngineId, StringComparison.OrdinalIgnoreCase))
            {
                return engine;
            }
        }

        return BuiltInEngines[0];
    }

    public static string FormatSearchUrl(SearchEnginePreset engine, string query)
    {
        var encoded = Uri.EscapeDataString(query.Trim());
        if (engine.UrlTemplate.Contains("{query}", StringComparison.Ordinal))
        {
            return engine.UrlTemplate.Replace("{query}", encoded, StringComparison.Ordinal);
        }

        if (engine.UrlTemplate.Contains("%s", StringComparison.Ordinal))
        {
            return engine.UrlTemplate.Replace("%s", encoded, StringComparison.Ordinal);
        }

        return engine.UrlTemplate + encoded;
    }

    public static bool TryValidateCustomEngineTemplate(string name, string urlTemplate, out string error)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Engine name is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(urlTemplate))
        {
            error = "URL template is required.";
            return false;
        }

        var candidate = urlTemplate.Trim()
            .Replace("{query}", "test", StringComparison.Ordinal)
            .Replace("%s", "test", StringComparison.Ordinal);

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "Template must be a valid http:// or https:// URL.";
            return false;
        }

        if (!urlTemplate.Contains("{query}", StringComparison.Ordinal) &&
            !urlTemplate.Contains("%s", StringComparison.Ordinal))
        {
            error = "Template must include {query} or %s placeholder.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static string ResolveInputToUrl(string? rawInput, BrowserSettings settings)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return "velo://newtab";
        }

        var trimmed = rawInput.Trim();

        if (trimmed.Equals("velo://newtab", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed.ToLowerInvariant();
        }

        // Support quick keyword bang prefix like "@g cats" or "@ddg rust"
        var spaceIndex = trimmed.IndexOf(' ');
        if (spaceIndex > 1 && trimmed[0] == '@')
        {
            var prefix = trimmed[..spaceIndex];
            var rest = trimmed[(spaceIndex + 1)..].Trim();
            if (!string.IsNullOrEmpty(rest))
            {
                foreach (var engine in GetAllEngines(settings))
                {
                    if (string.Equals(engine.Keyword, prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        return FormatSearchUrl(engine, rest);
                    }
                }
            }
        }

        // Explicit safe schemes
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var explicitUri) &&
            (explicitUri.Scheme == Uri.UriSchemeHttp ||
             explicitUri.Scheme == Uri.UriSchemeHttps ||
             explicitUri.Scheme == Uri.UriSchemeFile ||
             explicitUri.Scheme.Equals("edge", StringComparison.OrdinalIgnoreCase) ||
             explicitUri.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase)))
        {
            return explicitUri.AbsoluteUri;
        }

        if (!trimmed.Contains(' ') && LooksLikeHostOrIp(trimmed))
        {
            var scheme = IsLocalAddress(trimmed) ? "http://" : "https://";
            if (Uri.TryCreate(scheme + trimmed, UriKind.Absolute, out var inferredUri))
            {
                return inferredUri.AbsoluteUri;
            }
        }

        var activeEngine = ResolveSelectedEngine(settings);
        return FormatSearchUrl(activeEngine, trimmed);
    }

    private static bool LooksLikeHostOrIp(string input)
    {
        var hostPart = StripPathAndPort(input);
        if (string.IsNullOrEmpty(hostPart))
        {
            return false;
        }

        if (hostPart.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(hostPart, out _))
        {
            return true;
        }

        if (hostPart.StartsWith('.') || hostPart.EndsWith('.') || hostPart.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        var dotIndex = hostPart.LastIndexOf('.');
        if (dotIndex <= 0 || dotIndex >= hostPart.Length - 1)
        {
            return false;
        }

        var tld = hostPart[(dotIndex + 1)..];
        if (tld.Length < 2 || tld.Length > 24)
        {
            return false;
        }

        foreach (var ch in tld)
        {
            if (!char.IsLetterOrDigit(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLocalAddress(string input)
    {
        var hostPart = StripPathAndPort(input);
        if (hostPart.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(hostPart, out var ip))
        {
            return IPAddress.IsLoopback(ip) || ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
        }

        return false;
    }

    private static string StripPathAndPort(string input)
    {
        var slashIdx = input.IndexOfAny(['/', '?', '#']);
        var authority = slashIdx >= 0 ? input[..slashIdx] : input;

        if (authority.StartsWith('[') && authority.Contains(']'))
        {
            var closeIdx = authority.IndexOf(']');
            return authority[1..closeIdx];
        }

        var colonIdx = authority.IndexOf(':');
        return colonIdx > 0 ? authority[..colonIdx] : authority;
    }
}
