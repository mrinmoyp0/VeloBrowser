using System.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace VeloBrowser.Services;

public sealed record MemorySnapshot(
    long ShellWorkingSetBytes,
    long ShellPrivateBytes,
    long EngineWorkingSetBytes,
    long EnginePrivateBytes,
    int EngineProcessCount,
    IReadOnlyList<string> ProcessBreakdown
)
{
    public long TotalWorkingSetBytes => ShellWorkingSetBytes + EngineWorkingSetBytes;
    public long TotalPrivateBytes => ShellPrivateBytes + EnginePrivateBytes;

    public string FormatSummary() =>
        $"RAM: {TotalWorkingSetBytes / (1024 * 1024)} MB ({EngineProcessCount + 1} proc)";
}

public static class ResourceMonitorService
{
    public static MemorySnapshot CaptureSnapshot(CoreWebView2Environment? environment, bool includeBreakdown = false)
    {
        long shellWs = 0;
        long shellPriv = 0;
        using (var self = Process.GetCurrentProcess())
        {
            shellWs = self.WorkingSet64;
            shellPriv = self.PrivateMemorySize64;
        }

        long engineWs = 0;
        long enginePriv = 0;
        var engineCount = 0;
        var breakdown = includeBreakdown ? new List<string>() : [];

        if (environment is not null)
        {
            try
            {
                var infos = environment.GetProcessInfos();
                foreach (var info in infos)
                {
                    try
                    {
                        using var proc = Process.GetProcessById(info.ProcessId);
                        var ws = proc.WorkingSet64;
                        var priv = proc.PrivateMemorySize64;
                        engineWs += ws;
                        enginePriv += priv;
                        engineCount++;
                        if (includeBreakdown)
                        {
                            breakdown.Add($"{info.Kind}#{info.ProcessId}:WS={ws / (1024.0 * 1024.0):F1}MB,Priv={priv / (1024.0 * 1024.0):F1}MB");
                        }
                    }
                    catch
                    {
                        // Process may have exited between GetProcessInfos and GetProcessById.
                    }
                }
            }
            catch
            {
                // Ignore transient environment disposal states.
            }
        }

        return new MemorySnapshot(shellWs, shellPriv, engineWs, enginePriv, engineCount, breakdown);
    }
}
