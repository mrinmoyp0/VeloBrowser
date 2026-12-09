using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace VeloBrowser.Installer;

public sealed class PreflightStatus
{
    public string? WebView2Version { get; set; }
    public string? DotNet10DesktopVersion { get; set; }
    public bool PayloadIsSelfContained { get; set; }
}

public static class SetupEngine
{
    public const string ProductName = "VeloBrowser";
    public const string ProductVersion = "1.0.0";
    public const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\VeloBrowser";
    private const string PayloadResourceName = "VeloBrowserPayload.zip";

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", ProductName);

    public static string UserDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductName);

    public static string DesktopShortcutPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "VeloBrowser.lnk");

    public static string StartMenuFolderPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ProductName);

    public static PreflightStatus CheckPreflight()
    {
        var status = new PreflightStatus
        {
            WebView2Version = DetectWebView2Version(),
            DotNet10DesktopVersion = DetectDotNet10DesktopVersion(),
            PayloadIsSelfContained = CheckPayloadSelfContained()
        };
        return status;
    }

    public static Task InstallAsync(
        string installDir,
        bool createDesktopShortcut,
        bool createStartMenuShortcuts,
        IProgress<(int Percent, string Message)>? progress = null)
    {
        return Task.Run(() => InstallCore(installDir, createDesktopShortcut, createStartMenuShortcuts, progress));
    }

    public static int RunSilentInstall(string? customDir, bool launchAfter)
    {
        try
        {
            var targetDir = string.IsNullOrWhiteSpace(customDir) ? DefaultInstallDir : customDir!;
            InstallCore(targetDir, createDesktopShortcut: true, createStartMenuShortcuts: true, progress: null);

            if (launchAfter)
            {
                var exe = Path.Combine(targetDir, "VeloBrowser.exe");
                if (File.Exists(exe))
                {
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                }
            }

            return 0;
        }
        catch
        {
            return 1;
        }
    }

    public static Task UninstallAsync(
        string? customDir,
        bool purgeUserData,
        IProgress<(int Percent, string Message)>? progress = null)
    {
        return Task.Run(() => UninstallCore(customDir, purgeUserData, progress));
    }

    public static int RunSilentUninstall(string? customDir, bool purgeUserData)
    {
        try
        {
            UninstallCore(customDir, purgeUserData, progress: null);
            return 0;
        }
        catch
        {
            return 1;
        }
    }

    private static void InstallCore(
        string installDir,
        bool createDesktopShortcut,
        bool createStartMenuShortcuts,
        IProgress<(int Percent, string Message)>? progress)
    {
        var fullTargetDir = Path.GetFullPath(installDir)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullTargetPrefix = fullTargetDir + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(fullTargetDir);

        // Ensure running VeloBrowser instances in target dir are stopped cleanly before overwriting
        StopRunningInstancesInDir(fullTargetDir);

        progress?.Report((10, "Extracting VeloBrowser program files..."));

        long totalBytesExtracted = 0;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName)
            ?? throw new InvalidOperationException("Installer payload resource is missing."))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            var entries = archive.Entries.Where(static e => !string.IsNullOrEmpty(e.Name)).ToList();
            var count = Math.Max(1, entries.Count);

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var destPath = Path.GetFullPath(Path.Combine(fullTargetDir, entry.FullName));
                if (!destPath.StartsWith(fullTargetPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Unsafe zip entry path: {entry.FullName}");
                }

                var parentDir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(parentDir))
                {
                    Directory.CreateDirectory(parentDir);
                }

                entry.ExtractToFile(destPath, overwrite: true);
                totalBytesExtracted += entry.Length;

                var pct = 10 + (int)((i + 1) * 65.0 / count);
                progress?.Report((pct, $"Installed {entry.Name}"));
            }
        }

        progress?.Report((80, "Copying uninstaller..."));
        var currentExe = Process.GetCurrentProcess().MainModule?.FileName;
        var uninstallExePath = Path.Combine(fullTargetDir, "UninstallVeloBrowser.exe");
        if (!string.IsNullOrEmpty(currentExe) &&
            File.Exists(currentExe) &&
            !string.Equals(Path.GetFullPath(currentExe), uninstallExePath, StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(currentExe, uninstallExePath, overwrite: true);
        }

        var browserExePath = Path.Combine(fullTargetDir, "VeloBrowser.exe");
        if (!File.Exists(browserExePath))
        {
            throw new FileNotFoundException("VeloBrowser.exe was not found in extracted payload.", browserExePath);
        }

        progress?.Report((88, "Creating Windows shortcuts..."));
        if (createDesktopShortcut)
        {
            CreateShortcut(DesktopShortcutPath, browserExePath, string.Empty, "Fast, low-resource native Windows browser");
        }

        if (createStartMenuShortcuts)
        {
            Directory.CreateDirectory(StartMenuFolderPath);
            CreateShortcut(
                Path.Combine(StartMenuFolderPath, "VeloBrowser.lnk"),
                browserExePath,
                string.Empty,
                "Fast, low-resource native Windows browser");
            CreateShortcut(
                Path.Combine(StartMenuFolderPath, "VeloBrowser (Incognito).lnk"),
                browserExePath,
                "--incognito",
                "Launch VeloBrowser in private Incognito mode");
            if (File.Exists(uninstallExePath))
            {
                CreateShortcut(
                    Path.Combine(StartMenuFolderPath, "Uninstall VeloBrowser.lnk"),
                    uninstallExePath,
                    "--uninstall",
                    "Uninstall VeloBrowser");
            }
        }

        progress?.Report((95, "Registering in Windows Installed Apps..."));
        RegisterUninstallEntry(fullTargetDir, browserExePath, uninstallExePath, totalBytesExtracted);
        progress?.Report((100, "Installation complete."));
    }

    private static void UninstallCore(
        string? customDir,
        bool purgeUserData,
        IProgress<(int Percent, string Message)>? progress)
    {
        var installDir = ResolveInstalledDir(customDir);
        progress?.Report((15, "Closing running VeloBrowser instances..."));
        StopRunningInstancesInDir(installDir);

        progress?.Report((35, "Removing shortcuts..."));
        if (File.Exists(DesktopShortcutPath))
        {
            File.Delete(DesktopShortcutPath);
        }

        if (Directory.Exists(StartMenuFolderPath))
        {
            Directory.Delete(StartMenuFolderPath, recursive: true);
        }

        progress?.Report((55, "Removing Windows Apps registration..."));
        Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, throwOnMissingSubKey: false);

        progress?.Report((75, "Removing program files..."));
        var currentExe = Path.GetFullPath(Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty);
        if (Directory.Exists(installDir))
        {
            var normalizedInstallPrefix = Path.GetFullPath(installDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var runningInsideInstallDir = currentExe.StartsWith(
                normalizedInstallPrefix,
                StringComparison.OrdinalIgnoreCase);

            if (!runningInsideInstallDir)
            {
                Directory.Delete(installDir, recursive: true);
            }
            else
            {
                foreach (var file in Directory.GetFiles(installDir, "*", SearchOption.AllDirectories))
                {
                    if (!string.Equals(Path.GetFullPath(file), currentExe, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }

                ScheduleSelfDirectoryCleanup(installDir);
            }
        }

        if (purgeUserData && Directory.Exists(UserDataDir))
        {
            progress?.Report((90, "Removing saved user settings and cache..."));
            try { Directory.Delete(UserDataDir, recursive: true); } catch { }
        }

        progress?.Report((100, "VeloBrowser uninstalled."));
    }

    public static string ResolveInstalledDir(string? customDir)
    {
        if (!string.IsNullOrWhiteSpace(customDir))
        {
            return Path.GetFullPath(customDir!);
        }

        using var key = Registry.CurrentUser.OpenSubKey(UninstallRegPath);
        var fromReg = key?.GetValue("InstallLocation") as string;
        if (!string.IsNullOrWhiteSpace(fromReg))
        {
            return Path.GetFullPath(fromReg!);
        }

        return Path.GetFullPath(DefaultInstallDir);
    }

    private static void RegisterUninstallEntry(string installDir, string browserExePath, string uninstallExePath, long sizeBytes)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath)
            ?? throw new InvalidOperationException("Unable to create uninstall registry entry.");

        key.SetValue("DisplayName", ProductName, RegistryValueKind.String);
        key.SetValue("DisplayVersion", ProductVersion, RegistryValueKind.String);
        key.SetValue("Publisher", "VeloBrowser", RegistryValueKind.String);
        key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
        key.SetValue("DisplayIcon", browserExePath + ",0", RegistryValueKind.String);
        key.SetValue("UninstallString", $"\"{uninstallExePath}\" --uninstall", RegistryValueKind.String);
        key.SetValue("QuietUninstallString", $"\"{uninstallExePath}\" --uninstall /S", RegistryValueKind.String);
        key.SetValue("EstimatedSize", Math.Max(1, (int)(sizeBytes / 1024)), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static void StopRunningInstancesInDir(string installDir)
    {
        var fullTarget = Path.GetFullPath(installDir);
        foreach (var proc in Process.GetProcessesByName("VeloBrowser"))
        {
            try
            {
                var path = proc.MainModule?.FileName;
                if (!string.IsNullOrEmpty(path) &&
                    Path.GetFullPath(path).StartsWith(fullTarget, StringComparison.OrdinalIgnoreCase))
                {
                    proc.Kill();
                    proc.WaitForExit(3000);
                }
            }
            catch
            {
                // Ignore access/exit races.
            }
            finally
            {
                proc.Dispose();
            }
        }
    }

    private static void ScheduleSelfDirectoryCleanup(string installDir)
    {
        try
        {
            var args = $"/c ping -n 2 127.0.0.1 >nul & rmdir /s /q \"{installDir}\"";
            Process.Start(new ProcessStartInfo("cmd.exe", args)
            {
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            });
        }
        catch
        {
            // Non-critical if delayed folder cleanup fails.
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetExe, string arguments, string description)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell COM class is unavailable.");

        var shell = Activator.CreateInstance(shellType);
        object? shortcut = null;
        try
        {
            shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, [shortcutPath]);
            if (shortcut is null) return;

            var scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, [targetExe]);
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, [Path.GetDirectoryName(targetExe) ?? string.Empty]);
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, [targetExe + ",0"]);
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, [description]);
            if (!string.IsNullOrEmpty(arguments))
            {
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, [arguments]);
            }

            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut)) Marshal.ReleaseComObject(shortcut);
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }
    }

    private static string? DetectWebView2Version()
    {
        const string clientGuid = @"{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
        string[] paths =
        [
            $@"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{clientGuid}",
            $@"SOFTWARE\Microsoft\EdgeUpdate\Clients\{clientGuid}"
        ];

        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            foreach (var subPath in paths)
            {
                using var key = root.OpenSubKey(subPath);
                var pv = key?.GetValue("pv") as string;
                if (!string.IsNullOrWhiteSpace(pv) && pv != "0.0.0.0")
                {
                    return pv;
                }
            }
        }

        return null;
    }

    private static string? DetectDotNet10DesktopVersion()
    {
        var sharedRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "dotnet",
            "shared",
            "Microsoft.WindowsDesktop.App");

        if (!Directory.Exists(sharedRoot))
        {
            return null;
        }

        return Directory.GetDirectories(sharedRoot)
            .Select(Path.GetFileName)
            .Where(static n => !string.IsNullOrEmpty(n) && n!.StartsWith("10.", StringComparison.Ordinal))
            .OrderByDescending(static n => n, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static bool CheckPayloadSelfContained()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName);
        if (stream is null) return false;

        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        return archive.Entries.Any(static e =>
            e.Name.Equals("hostfxr.dll", StringComparison.OrdinalIgnoreCase));
    }
}
