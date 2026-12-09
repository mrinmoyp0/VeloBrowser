using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Forms;

namespace VeloBrowser.Installer;

public partial class MainWindow : Window
{
    private readonly bool _isUninstall;
    private readonly string? _customDir;
    private bool _finished;

    public MainWindow(bool isUninstall, string? customDir)
    {
        InitializeComponent();
        _isUninstall = isUninstall;
        _customDir = customDir;

        if (_isUninstall)
        {
            Title = "Uninstall VeloBrowser";
            HeaderTitleText.Text = "Uninstall VeloBrowser";
            HeaderSubText.Text = "Remove VeloBrowser from this Windows user profile";
            InstallOptionsPanel.Visibility = Visibility.Collapsed;
            UninstallOptionsPanel.Visibility = Visibility.Visible;
            ActionButton.Content = "Uninstall";
            StatusText.Text = $"Target location: {SetupEngine.ResolveInstalledDir(_customDir)}";
        }
        else
        {
            InstallDirBox.Text = string.IsNullOrWhiteSpace(_customDir)
                ? SetupEngine.DefaultInstallDir
                : _customDir!;
        }

        LoadPreflight();
    }

    private void LoadPreflight()
    {
        var status = SetupEngine.CheckPreflight();
        WebViewStatusText.Text = status.WebView2Version is not null
            ? $"WebView2 Runtime: Ready (v{status.WebView2Version})"
            : "WebView2 Runtime: Not detected (Edge WebView2 Runtime required)";

        if (status.PayloadIsSelfContained)
        {
            DotNetStatusText.Text = ".NET Desktop Runtime: Bundled (self-contained)";
        }
        else if (status.DotNet10DesktopVersion is not null)
        {
            DotNetStatusText.Text = $".NET 10 Desktop Runtime: Ready (v{status.DotNet10DesktopVersion})";
        }
        else
        {
            DotNetStatusText.Text = ".NET 10 Desktop Runtime: Missing (download at dotnet.microsoft.com)";
        }
    }

    private void BrowseDir_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select folder to install VeloBrowser",
            SelectedPath = Directory.Exists(InstallDirBox.Text) ? InstallDirBox.Text : SetupEngine.DefaultInstallDir
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            InstallDirBox.Text = Path.Combine(dialog.SelectedPath, "VeloBrowser");
        }
    }

    private async void ActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_finished)
        {
            Close();
            return;
        }

        ActionButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        SetupProgressBar.Visibility = Visibility.Visible;

        var progress = new Progress<(int Percent, string Message)>(update =>
        {
            SetupProgressBar.Value = update.Percent;
            StatusText.Text = update.Message;
        });

        try
        {
            if (_isUninstall)
            {
                await SetupEngine.UninstallAsync(_customDir, PurgeUserDataCheck.IsChecked == true, progress);
                _finished = true;
                ActionButton.Content = "Finish";
                ActionButton.IsEnabled = true;
            }
            else
            {
                var installDir = InstallDirBox.Text.Trim();
                if (string.IsNullOrWhiteSpace(installDir))
                {
                    installDir = SetupEngine.DefaultInstallDir;
                }

                await SetupEngine.InstallAsync(
                    installDir,
                    DesktopShortcutCheck.IsChecked == true,
                    StartMenuShortcutCheck.IsChecked == true,
                    progress);

                if (LaunchAfterInstallCheck.IsChecked == true)
                {
                    var exe = Path.Combine(installDir, "VeloBrowser.exe");
                    if (File.Exists(exe))
                    {
                        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                    }
                }

                _finished = true;
                ActionButton.Content = "Finish";
                ActionButton.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Setup failed: {ex.Message}";
            ActionButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();
}
