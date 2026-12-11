using System.Diagnostics;
using System.Windows;
using VeloBrowser.Services;

namespace VeloBrowser;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var startIncognito = false;
        string? smokeReportPath = null;

        foreach (var arg in e.Args)
        {
            if (arg.Equals("--incognito", StringComparison.OrdinalIgnoreCase))
            {
                startIncognito = true;
            }
            else if (arg.StartsWith("--wait-pid=", StringComparison.OrdinalIgnoreCase) &&
                     int.TryParse(arg.AsSpan("--wait-pid=".Length), out var parentPid))
            {
                try
                {
                    using var proc = Process.GetProcessById(parentPid);
                    proc.WaitForExit(3000);
                }
                catch
                {
                    // Parent already exited.
                }
            }
            else if (arg.StartsWith("--smoke-test=", StringComparison.OrdinalIgnoreCase))
            {
                smokeReportPath = arg["--smoke-test=".Length..].Trim('"');
            }
        }

        if (!startIncognito && smokeReportPath is null)
        {
            startIncognito = SettingsStore.Load().StartIncognitoByDefault;
        }

        var window = new MainWindow(startIncognito, smokeReportPath);
        window.Show();
    }
}
