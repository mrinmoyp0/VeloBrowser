using System.IO;
using System.Net.Http;
using System.Text;

namespace VeloBrowser.Services;

public sealed record FilterSyncResult(bool Success, int DomainCount, string Message);

public static class FilterListSyncService
{
    public const int MaxCommunityDomains = 120_000;

    public static IReadOnlyList<(string Name, string Url)> Sources { get; } =
    [
        ("Peter Lowe AdServers", "https://pgl.yoyo.org/adservers/serverlist.php?hostformat=hosts&showintro=0&mimetype=plaintext"),
        ("HaGeZi Multi Light", "https://raw.githubusercontent.com/hagezi/dns-blocklists/main/domains/light.txt"),
        ("AdGuard DNS Filter", "https://adguardteam.github.io/AdGuardSDNSFilter/Filters/filter.txt")
    ];

    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public static async Task<FilterSyncResult> SyncAsync(string outputPath, CancellationToken ct = default)
    {
        var collected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var succeededSources = 0;
        var errors = new List<string>();

        foreach (var (name, url) in Sources)
        {
            if (collected.Count >= MaxCommunityDomains) break;

            try
            {
                using var resp = await SharedHttp.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    errors.Add($"{name}: HTTP {(int)resp.StatusCode}");
                    continue;
                }

                using var stream = await resp.Content.ReadAsStreamAsync(ct);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                while (await reader.ReadLineAsync(ct) is { } line)
                {
                    if (AdBlockEngine.TryParseRuleDomain(line, out var domain))
                    {
                        collected.Add(domain);
                        if (collected.Count >= MaxCommunityDomains) break;
                    }
                }

                succeededSources++;
            }
            catch (Exception ex)
            {
                errors.Add($"{name}: {ex.Message}");
            }
        }

        if (succeededSources == 0 || collected.Count == 0)
        {
            var reason = errors.Count > 0 ? string.Join("; ", errors.Take(2)) : "No filter sources reachable.";
            return new FilterSyncResult(false, 0, $"Sync failed ({reason})");
        }

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = outputPath + ".tmp";
        await File.WriteAllLinesAsync(tempPath, collected.OrderBy(static d => d, StringComparer.Ordinal), ct);
        File.Move(tempPath, outputPath, overwrite: true);

        return new FilterSyncResult(
            true,
            collected.Count,
            $"Synced {collected.Count:N0} domains from {succeededSources}/{Sources.Count} lists.");
    }
}
