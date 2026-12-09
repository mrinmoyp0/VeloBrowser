using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace VeloBrowser.Installer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var isUninstall = e.Args.Any(static a =>
            a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) ||
            Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0])
                .IndexOf("Uninstall", StringComparison.OrdinalIgnoreCase) >= 0;

        var silent = e.Args.Any(static a =>
            a.Equals("/S", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--silent", StringComparison.OrdinalIgnoreCase));

        var noLaunch = e.Args.Any(static a =>
            a.Equals("/NO-LAUNCH", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--no-launch", StringComparison.OrdinalIgnoreCase));

        var purgeData = e.Args.Any(static a =>
            a.Equals("--purge", StringComparison.OrdinalIgnoreCase));

        string? customDir = null;
        foreach (var arg in e.Args)
        {
            if (arg.StartsWith("/DIR=", StringComparison.OrdinalIgnoreCase))
            {
                customDir = arg.Substring(5).Trim('"');
            }
            else if (arg.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
            {
                customDir = arg.Substring(6).Trim('"');
            }
        }

        if (silent)
        {
            var exitCode = isUninstall
                ? SetupEngine.RunSilentUninstall(customDir, purgeData)
                : SetupEngine.RunSilentInstall(customDir, !noLaunch);
            Shutdown(exitCode);
            return;
        }

        var window = new MainWindow(isUninstall, customDir);
        window.Show();
    }
}
