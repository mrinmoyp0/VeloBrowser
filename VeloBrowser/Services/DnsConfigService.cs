using System.Net;
using System.Text;
using VeloBrowser.Models;

namespace VeloBrowser.Services;

public static class DnsConfigService
{
    public static IReadOnlyList<DnsProviderPreset> Presets { get; } =
    [
        new("system", "System Default", "", "", "Uses Windows OS DNS configuration"),
        new("cloudflare", "Cloudflare (1.1.1.1)", "https://cloudflare-dns.com/dns-query", "1.1.1.1", "Fast privacy-focused DoH"),
        new("cloudflare-security", "Cloudflare Security", "https://security.cloudflare-dns.com/dns-query", "1.1.1.2", "Blocks malware & phishing domains"),
        new("quad9", "Quad9 (9.9.9.9)", "https://dns.quad9.net/dns-query", "9.9.9.9", "Security blocklist & strict privacy"),
        new("adguard", "AdGuard DNS", "https://dns.adguard-dns.com/dns-query", "94.140.14.14", "DNS-level ad & tracker blocking"),
        new("google", "Google Public DNS", "https://dns.google/dns-query", "8.8.8.8", "Global low-latency DoH"),
        new("custom", "Custom DoH / IP", "", "", "Enter any HTTPS DoH URL or known IP")
    ];

    public static DnsProviderPreset ResolvePreset(string? id)
    {
        foreach (var preset in Presets)
        {
            if (string.Equals(preset.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return preset;
            }
        }

        return Presets[0];
    }

    public static bool TryResolveDohTemplate(BrowserSettings settings, out string dohTemplate, out string? error)
    {
        dohTemplate = string.Empty;
        error = null;

        if (settings.DnsMode == DnsMode.System ||
            string.Equals(settings.DnsProviderId, "system", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.Equals(settings.DnsProviderId, "custom", StringComparison.OrdinalIgnoreCase))
        {
            var preset = ResolvePreset(settings.DnsProviderId);
            if (!string.IsNullOrEmpty(preset.DohTemplate))
            {
                dohTemplate = preset.DohTemplate;
                return true;
            }
        }

        return TryNormalizeCustomDnsToDoh(settings.CustomDnsInput, out dohTemplate, out error);
    }

    public static bool TryNormalizeCustomDnsToDoh(string? rawInput, out string dohTemplate, out string? error)
    {
        dohTemplate = string.Empty;
        error = null;

        if (string.IsNullOrWhiteSpace(rawInput))
        {
            error = "Enter a DoH URL (https://...) or a known DNS IP.";
            return false;
        }

        var trimmed = rawInput.Trim();

        // Map well-known DNS IPs to their official DoH templates
        switch (trimmed)
        {
            case "1.1.1.1":
            case "1.0.0.1":
                dohTemplate = "https://cloudflare-dns.com/dns-query";
                return true;
            case "1.1.1.2":
            case "1.0.0.2":
                dohTemplate = "https://security.cloudflare-dns.com/dns-query";
                return true;
            case "1.1.1.3":
            case "1.0.0.3":
                dohTemplate = "https://family.cloudflare-dns.com/dns-query";
                return true;
            case "9.9.9.9":
            case "149.112.112.112":
                dohTemplate = "https://dns.quad9.net/dns-query";
                return true;
            case "94.140.14.14":
            case "94.140.15.15":
                dohTemplate = "https://dns.adguard-dns.com/dns-query";
                return true;
            case "8.8.8.8":
            case "8.8.4.4":
                dohTemplate = "https://dns.google/dns-query";
                return true;
            case "208.67.222.222":
            case "208.67.220.220":
                dohTemplate = "https://doh.opendns.com/dns-query";
                return true;
        }

        if (IPAddress.TryParse(trimmed, out _))
        {
            error = $"Plain UDP IP '{trimmed}' has no known DoH template mapping. Enter its https:// DoH endpoint URL (e.g. https://dns.nextdns.io/<id>) for browser-level enforcement.";
            return false;
        }

        // Strip RFC 8484 optional {?dns} suffix for clean validation, keep template intact if valid
        var probeTarget = trimmed.Replace("{?dns}", "", StringComparison.OrdinalIgnoreCase);

        if (trimmed.Contains('"') || trimmed.Contains(' ') || trimmed.Contains('\r') || trimmed.Contains('\n'))
        {
            error = "DoH URL must not contain spaces or quotes.";
            return false;
        }

        if (!Uri.TryCreate(probeTarget, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            error = "Custom DoH endpoint must be a valid https:// URL.";
            return false;
        }

        dohTemplate = trimmed;
        return true;
    }

    public static string BuildAdditionalBrowserArguments(BrowserSettings settings)
    {
        var args = new StringBuilder();

        // Low-resource background switches safe for WebView2
        args.Append("--disable-background-networking ");
        args.Append("--disable-sync ");
        args.Append("--no-pings ");
        args.Append("--disable-component-update ");
        args.Append("--disable-domain-reliability ");
        args.Append("--disable-breakpad ");
        args.Append("--disk-cache-size=33554432 ");
        args.Append("--js-flags=\"--optimize-for-size\" ");
        args.Append("--disable-features=AutofillServerCommunication,Translate,OptimizationHints,SpareRendererForSitePerProcess,MediaRouter");

        if (settings.DnsMode != DnsMode.System &&
            TryResolveDohTemplate(settings, out var dohTemplate, out _) &&
            !string.IsNullOrEmpty(dohTemplate))
        {
            var modeArg = settings.DnsMode == DnsMode.SecureDoH ? "secure" : "automatic";
            args.Append($" --dns-over-https-mode={modeArg}");
            args.Append($" --dns-over-https-templates=\"{dohTemplate}\"");
        }

        return args.ToString();
    }

    public static string GetShortDisplayLabel(BrowserSettings settings)
    {
        if (settings.DnsMode == DnsMode.System ||
            string.Equals(settings.DnsProviderId, "system", StringComparison.OrdinalIgnoreCase))
        {
            return "DNS: System";
        }

        if (!string.Equals(settings.DnsProviderId, "custom", StringComparison.OrdinalIgnoreCase))
        {
            var preset = ResolvePreset(settings.DnsProviderId);
            return $"DoH: {preset.Name.Split(' ')[0]}";
        }

        if (TryResolveDohTemplate(settings, out var url, out _) &&
            Uri.TryCreate(url.Replace("{?dns}", "", StringComparison.OrdinalIgnoreCase), UriKind.Absolute, out var parsed))
        {
            return $"DoH: {parsed.Host}";
        }

        return "DNS: Custom";
    }
}
