using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using VeloBrowser.Models;
using VeloBrowser.Services;

namespace VeloBrowser;

public partial class MainWindow : Window
{
    private const string NewTabAlias = "velo://newtab";
    private const string NewTabVirtualOriginUrl = "https://velo.newtab/";

    private static readonly JsonSerializerOptions CamelCaseJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly BrowserSettings _settings;
    private readonly AdBlockEngine _adBlockEngine;
    private readonly ObservableCollection<BrowserTabItem> _tabs = [];
    private readonly ObservableCollection<DownloadItemModel> _downloads = [];
    private readonly Stack<string> _closedNormalTabUrls = new();
    private readonly bool _windowIncognitoDefault;
    private readonly string? _smokeReportPath;
    private readonly DispatcherTimer _ecoMaintenanceTimer;

    private CoreWebView2Environment? _sharedEnvironment;
    private Task<CoreWebView2Environment>? _sharedEnvironmentTask;
    private BrowserTabItem? _activeTab;
    private bool _suppressSettingsEvents;
    private bool _isClosing;

    public MainWindow(bool startIncognito = false, string? smokeReportPath = null)
    {
        InitializeComponent();

        _windowIncognitoDefault = startIncognito;
        _smokeReportPath = smokeReportPath;
        _settings = smokeReportPath is null
            ? SettingsStore.Load()
            : new BrowserSettings
            {
                DnsMode = DnsMode.SecureDoH,
                DnsProviderId = "cloudflare",
                AdBlockEnabled = true,
                EcoModeEnabled = true,
                RestoreSessionTabs = false,
                DownloadDirectory = SettingsStore.GetDefaultDownloadDirectory()
            };
        _adBlockEngine = smokeReportPath is null
            ? AdBlockEngine.LoadFromDisk(SettingsStore.CustomBlocklistPath, _settings.AdBlockAllowlist, SettingsStore.CommunityBlocklistPath)
            : new AdBlockEngine(null, _settings.AdBlockAllowlist);

        TabsItemsControl.ItemsSource = _tabs;
        DownloadsItemsControl.ItemsSource = _downloads;

        _ecoMaintenanceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _ecoMaintenanceTimer.Tick += EcoMaintenanceTimer_Tick;
        _ecoMaintenanceTimer.Start();

        StateChanged += MainWindow_StateChanged;
        Closing += MainWindow_Closing;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        Loaded += MainWindow_Loaded;

        InitializeSettingsUi();
        ApplyHeaderTheme(_windowIncognitoDefault);
        UpdateSearchEngineBadge();
        UpdateDnsEcoBanner(null);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(WindowProcHook);
        }

        base.OnSourceInitialized(e);
    }

    private IntPtr WindowProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_GETMINMAXINFO = 0x0024;
        if (msg == WM_GETMINMAXINFO)
        {
            if (ApplyWorkAreaMinMaxInfo(hwnd, lParam))
            {
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    private bool ApplyWorkAreaMinMaxInfo(IntPtr hwnd, IntPtr lParam)
    {
        const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
        var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero)
        {
            return false;
        }

        var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo))
        {
            return false;
        }

        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        var rcWork = monitorInfo.rcWork;
        var rcMonitor = monitorInfo.rcMonitor;
        mmi.ptMaxPosition.x = rcWork.left - rcMonitor.left;
        mmi.ptMaxPosition.y = rcWork.top - rcMonitor.top;
        mmi.ptMaxSize.x = rcWork.right - rcWork.left;
        mmi.ptMaxSize.y = rcWork.bottom - rcWork.top;

        var dpi = VisualTreeHelper.GetDpi(this);
        var minW = (int)Math.Round(MinWidth * dpi.DpiScaleX);
        var minH = (int)Math.Round(MinHeight * dpi.DpiScaleY);
        if (minW > 0) mmi.ptMinTrackSize.x = Math.Max(mmi.ptMinTrackSize.x, minW);
        if (minH > 0) mmi.ptMinTrackSize.y = Math.Max(mmi.ptMinTrackSize.y, minH);

        Marshal.StructureToPtr(mmi, lParam, true);
        return true;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private static bool IsNewTabUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) &&
        (url.Equals(NewTabAlias, StringComparison.OrdinalIgnoreCase) ||
         url.StartsWith(NewTabVirtualOriginUrl, StringComparison.OrdinalIgnoreCase));

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_smokeReportPath))
        {
            await RunSmokeVerificationAsync(_smokeReportPath);
            return;
        }

        PlayEntranceAnimation();
        await RestoreOrCreateInitialTabsAsync();

        if (_settings.AdBlockEnabled &&
            _settings.AutoUpdateFilterLists &&
            (!File.Exists(SettingsStore.CommunityBlocklistPath) ||
             _settings.LastFilterUpdateUtc is null ||
             DateTime.UtcNow - _settings.LastFilterUpdateUtc.Value > TimeSpan.FromDays(7)))
        {
            _ = SyncCommunityFiltersInBackgroundAsync();
        }
    }

    private void PlayEntranceAnimation()
    {
        if (!_settings.EnableStartupAnimation)
        {
            RootGrid.Opacity = 1;
            RootSlideTransform.Y = 0;
            return;
        }

        RootGrid.Opacity = 0;
        RootSlideTransform.Y = 10;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        RootGrid.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = ease
        });
        RootSlideTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(280))
        {
            EasingFunction = ease
        });
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        // WM_GETMINMAXINFO constrains maximize bounds to Monitor rcWork so the taskbar stays visible
        RootGrid.Margin = new Thickness(0);
        MaxRestoreButton.Content = WindowState == WindowState.Maximized ? "❐" : "□";
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _isClosing = true;
        _ecoMaintenanceTimer.Stop();

        if (!_windowIncognitoDefault && _smokeReportPath is null)
        {
            var activeIdx = _activeTab is not null ? _tabs.IndexOf(_activeTab) : 0;
            SessionStore.SaveNormalTabs(_tabs, activeIdx);
            SettingsStore.Save(_settings);
        }

        foreach (var tab in _tabs.ToList())
        {
            DisposeTabWebView(tab);
        }
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && StudioSettingsOverlay.Visibility == Visibility.Visible)
        {
            e.Handled = true;
            CloseSettingsView();
            return;
        }

        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
        var alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;

        if (ctrl && !shift && e.Key == Key.T)
        {
            e.Handled = true;
            _ = CreateAndSelectTabAsync("velo://newtab", _windowIncognitoDefault);
        }
        else if (ctrl && shift && e.Key == Key.I)
        {
            e.Handled = true;
            _ = CreateAndSelectTabAsync("velo://newtab", isIncognito: true);
        }
        else if (ctrl && shift && e.Key == Key.N)
        {
            e.Handled = true;
            LaunchNewIncognitoWindow();
        }
        else if (ctrl && shift && e.Key == Key.T)
        {
            e.Handled = true;
            if (_closedNormalTabUrls.Count > 0)
            {
                _ = CreateAndSelectTabAsync(_closedNormalTabUrls.Pop(), isIncognito: false);
            }
        }
        else if (ctrl && !shift && e.Key == Key.W)
        {
            e.Handled = true;
            if (_activeTab is not null)
            {
                CloseTab(_activeTab);
            }
        }
        else if ((ctrl && e.Key == Key.L) || (alt && e.Key == Key.D))
        {
            e.Handled = true;
            AddressTextBox.Focus();
            AddressTextBox.SelectAll();
        }
        else if (e.Key == Key.F5 || (ctrl && e.Key == Key.R))
        {
            e.Handled = true;
            ReloadOrStopActiveTab();
        }
        else if (ctrl && e.Key == Key.J)
        {
            e.Handled = true;
            ToggleSidePanel(DownloadsPanel);
        }
        else if (ctrl && e.Key == Key.Tab)
        {
            e.Handled = true;
            CycleTab(shift ? -1 : 1);
        }
        else if (alt && e.Key == Key.Left)
        {
            e.Handled = true;
            BackButton_Click(sender, e);
        }
        else if (alt && e.Key == Key.Right)
        {
            e.Handled = true;
            ForwardButton_Click(sender, e);
        }
    }

    private async Task RunSmokeVerificationAsync(string reportPath)
    {
        var lines = new List<string>();
        try
        {
            // 1. Create Normal tab and navigate to local HTML referencing an ad script to test AdBlock WebResourceRequested
            var normalTab = await CreateAndSelectTabAsync("velo://newtab", isIncognito: false);
            var envCreated = _sharedEnvironment is not null && normalTab.IsInitialized;
            lines.Add($"ENV_INITIALIZED={envCreated}");
            lines.Add($"NORMAL_IN_PRIVATE={normalTab.WebView?.CoreWebView2?.Profile.IsInPrivateModeEnabled}");

            // Allow start page load + wordmark entrance animation to settle before capturing preview
            var startNavTcs = new TaskCompletionSource<bool>();
            void OnStartNavDone(object? s, CoreWebView2NavigationCompletedEventArgs e) => startNavTcs.TrySetResult(e.IsSuccess);
            normalTab.WebView!.CoreWebView2.NavigationCompleted += OnStartNavDone;
            // Re-trigger clean wait if initial nav hasn't already settled
            if (normalTab.IsLoading)
            {
                await Task.WhenAny(startNavTcs.Task, Task.Delay(3000));
            }
            normalTab.WebView.CoreWebView2.NavigationCompleted -= OnStartNavDone;
            await Task.Delay(1050);

            var reportDir = Path.GetDirectoryName(reportPath) ?? SettingsStore.AppDataRoot;
            Directory.CreateDirectory(reportDir);
            using (var spStream = File.Create(Path.Combine(reportDir, "startpage_liquid_glass.png")))
            {
                await normalTab.WebView.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, spStream);
            }

            // 1b. Verify maximize respects Windows taskbar using Win32 GetWindowRect vs MONITORINFO.rcWork
            var workArea = SystemParameters.WorkArea;
            WindowState = WindowState.Maximized;
            await Dispatcher.Yield(DispatcherPriority.Render);
            await Task.Delay(250);
            var hwnd = new WindowInteropHelper(this).Handle;
            GetWindowRect(hwnd, out var winRect);
            var dpi = VisualTreeHelper.GetDpi(this);
            var winLeftDip = winRect.left / dpi.DpiScaleX;
            var winTopDip = winRect.top / dpi.DpiScaleY;
            var winRightDip = winRect.right / dpi.DpiScaleX;
            var winBottomDip = winRect.bottom / dpi.DpiScaleY;
            var preservesTaskbar = winBottomDip <= workArea.Bottom + 2 &&
                                   winTopDip >= workArea.Top - 2 &&
                                   (winRightDip - winLeftDip) <= workArea.Width + 2 &&
                                   (winBottomDip - winTopDip) <= workArea.Height + 2;
            lines.Add($"WORK_AREA={workArea.Left},{workArea.Top},{workArea.Width}x{workArea.Height}");
            lines.Add($"MAX_WINRECT_DIP={winLeftDip:F0},{winTopDip:F0}->{winRightDip:F0},{winBottomDip:F0}");
            lines.Add($"MAXIMIZE_PRESERVES_TASKBAR={preservesTaskbar}");
            WindowState = WindowState.Normal;
            await Dispatcher.Yield(DispatcherPriority.Render);
            await Task.Delay(150);

            // 1c. Capture uncluttered Studio Settings overlay screenshot
            OpenSettingsView(NavAppearanceBtn);
            await Dispatcher.Yield(DispatcherPriority.Render);
            await Task.Delay(250);
            var w = Math.Max(1, (int)RootGrid.ActualWidth);
            var h = Math.Max(1, (int)RootGrid.ActualHeight);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(RootGrid);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var chStream = File.Create(Path.Combine(reportDir, "studio_settings_preview.png")))
            {
                enc.Save(chStream);
            }
            CloseSettingsView();

            // 1d. Verify Home Page Favorites CRUD (add, edit, remove via Liquid Glass modal)
            var beforeFavCount = FavoritesService.EnsureFavoritesInitialized(_settings).Count;
            await normalTab.WebView!.CoreWebView2.ExecuteScriptAsync("""
                (() => {
                    document.getElementById('addFavBtn').click();
                    document.getElementById('favTitleInput').value = 'Velo Smoke Site';
                    document.getElementById('favUrlInput').value = 'https://example.org/smoke';
                    document.getElementById('favTagInput').value = 'TEST';
                    document.getElementById('favSaveBtn').click();
                })();
                """);
            await Task.Delay(250);
            var addedFav = _settings.Favorites!.FirstOrDefault(f => f.Title == "Velo Smoke Site");
            var afterAddCount = _settings.Favorites!.Count;
            var domCountJson = await normalTab.WebView.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('#cardsGrid .tile').length");

            if (addedFav is not null)
            {
                await normalTab.WebView.CoreWebView2.ExecuteScriptAsync("""
                    (() => {
                        const tiles = document.querySelectorAll('#cardsGrid .tile');
                        const last = tiles[tiles.length - 1];
                        last.querySelector('.tile-ctrl-btn:not(.del)').click();
                        document.getElementById('favTitleInput').value = 'Velo Edited Site';
                        document.getElementById('favSaveBtn').click();
                    })();
                    """);
                await Task.Delay(200);
            }
            var editedOk = _settings.Favorites!.Any(f => f.Title == "Velo Edited Site");

            await normalTab.WebView.CoreWebView2.ExecuteScriptAsync("""
                (() => {
                    const tiles = document.querySelectorAll('#cardsGrid .tile');
                    const last = tiles[tiles.length - 1];
                    last.querySelector('.tile-ctrl-btn.del').click();
                })();
                """);
            await Task.Delay(200);
            var afterRemoveCount = _settings.Favorites!.Count;
            var favsCrudOk = afterAddCount == beforeFavCount + 1 &&
                             domCountJson == afterAddCount.ToString() &&
                             editedOk &&
                             afterRemoveCount == beforeFavCount;
            lines.Add($"FAVORITES_CRUD={beforeFavCount}->{afterAddCount}->{afterRemoveCount},edited={editedOk},domTiles={domCountJson}");
            lines.Add($"FAVORITES_CRUD_OK={favsCrudOk}");

            // 1e. Verify Home Page Search Bar arrow button (#goBtn) initiates search navigation
            var arrowNavTcs = new TaskCompletionSource<string>();
            ulong arrowNavId = 0;
            var arrowDoneTcs = new TaskCompletionSource<bool>();
            void OnArrowSearchNav(object? s, CoreWebView2NavigationStartingEventArgs navArgs)
            {
                if (navArgs.Uri.StartsWith("https://duckduckgo.com/", StringComparison.OrdinalIgnoreCase))
                {
                    arrowNavId = navArgs.NavigationId;
                    navArgs.Cancel = true;
                    arrowNavTcs.TrySetResult(navArgs.Uri);
                }
            }
            void OnArrowNavCompleted(object? s, CoreWebView2NavigationCompletedEventArgs e)
            {
                if (arrowNavId != 0 && e.NavigationId == arrowNavId)
                {
                    arrowDoneTcs.TrySetResult(true);
                }
            }
            normalTab.WebView.CoreWebView2.NavigationStarting += OnArrowSearchNav;
            normalTab.WebView.CoreWebView2.NavigationCompleted += OnArrowNavCompleted;
            await normalTab.WebView.CoreWebView2.ExecuteScriptAsync("""
                (() => {
                    const input = document.getElementById('q');
                    input.value = 'velo arrow test';
                    document.getElementById('goBtn').click();
                })();
                """);
            await Task.WhenAny(arrowNavTcs.Task, Task.Delay(3000));
            if (arrowNavId != 0)
            {
                await Task.WhenAny(arrowDoneTcs.Task, Task.Delay(1000));
            }
            normalTab.WebView.CoreWebView2.NavigationStarting -= OnArrowSearchNav;
            normalTab.WebView.CoreWebView2.NavigationCompleted -= OnArrowNavCompleted;
            normalTab.Url = NewTabAlias;
            var arrowWorked = arrowNavTcs.Task.IsCompletedSuccessfully &&
                              arrowNavTcs.Task.Result.Contains("q=velo%20arrow%20test", StringComparison.OrdinalIgnoreCase);
            lines.Add($"HOME_ARROW_SEARCH_URL={(arrowNavTcs.Task.IsCompletedSuccessfully ? arrowNavTcs.Task.Result : "NONE")}");
            lines.Add($"HOME_ARROW_SEARCH_WORKED={arrowWorked}");

            // Serve a realistic https:// adversarial page via WebResourceRequested to test stealth anti-adblock, popup, IPP Shadow DOM, and fake-link defense
            const string adversarialHtml = """
                <!doctype html>
                <html>
                <head>
                    <script>
                        window.__adScriptLoaded = false;
                        window.__adScriptErrored = false;
                        window.__burnerIppLoaded = false;
                        window.__babNotDetected = false;
                        window.__babDetected = false;
                        window.__notifResult = '';
                    </script>
                    <script src="https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js"
                            onload="window.__adScriptLoaded=true"
                            onerror="window.__adScriptErrored=true"></script>
                    <script src="https://blockadblock.com/blockadblock.js"></script>
                    <script src="https://random-burner-ipp.example/pfe/current/tag.min.js?zoneid=999"
                            onload="window.__burnerIppLoaded=true"></script>
                </head>
                <body>
                    <div id="bait" class="adsbox ad-banner" style="width:10px;height:10px;">&nbsp;</div>
                    <a id="fakeLink" href="https://propellerads.com/afu.php?zone=1">Download</a>
                    <div id="overlayTrap" style="position:fixed;left:0;top:0;width:100vw;height:100vh;z-index:99999;opacity:0;"></div>
                    <div id="ippShadowHost" style="position:fixed;right:12px;top:12px;width:320px;height:240px;z-index:2147483647;"></div>
                    <script>
                        try {
                            const host = document.getElementById('ippShadowHost');
                            const sr = host.attachShadow({ mode: 'closed' });
                            sr.innerHTML = '<div><div>Messages</div><button>✕</button><div>Flipkart 90% Off Sales - Only For UPI users iPhone 11 Pro @ Rs.1999</div><a href="https://random-promo-redirect.example/offer">Reply</a><button>Like</button><button>View</button></div>';
                        } catch {}
                        try {
                            if (window.Notification && Notification.requestPermission) {
                                Notification.requestPermission().then(r => { window.__notifResult = r; });
                            }
                        } catch {}
                        try {
                            if (window.blockAdBlock) {
                                window.blockAdBlock.onDetected(function(){ window.__babDetected = true; });
                                window.blockAdBlock.onNotDetected(function(){ window.__babNotDetected = true; });
                                window.blockAdBlock.check();
                            }
                        } catch {}
                        try { window.open('https://popads.net/pop.html', '_blank'); } catch {}
                    </script>
                </body>
                </html>
                """;

            void SmokeHtmlHandler(object? s, CoreWebView2WebResourceRequestedEventArgs reqArgs)
            {
                if (reqArgs.Request.Uri.StartsWith("https://smoke.example.test/", StringComparison.OrdinalIgnoreCase))
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(adversarialHtml);
                    reqArgs.Response = _sharedEnvironment!.CreateWebResourceResponse(
                        new MemoryStream(bytes, writable: false),
                        200,
                        "OK",
                        "Content-Type: text/html; charset=utf-8\r\n");
                }
            }

            var adPageTcs = new TaskCompletionSource<bool>();
            ulong smokeNavId = 0;
            void OnSmokeNavStart(object? s, CoreWebView2NavigationStartingEventArgs args)
            {
                if (args.Uri.StartsWith("https://smoke.example.test/", StringComparison.OrdinalIgnoreCase))
                {
                    smokeNavId = args.NavigationId;
                }
            }
            void OnNavDone(object? s, CoreWebView2NavigationCompletedEventArgs args)
            {
                if (smokeNavId != 0 && args.NavigationId == smokeNavId)
                {
                    adPageTcs.TrySetResult(args.IsSuccess);
                }
            }
            normalTab.WebView!.CoreWebView2.WebResourceRequested += SmokeHtmlHandler;
            normalTab.WebView.CoreWebView2.NavigationStarting += OnSmokeNavStart;
            normalTab.WebView.CoreWebView2.NavigationCompleted += OnNavDone;
            normalTab.WebView.CoreWebView2.Navigate("https://smoke.example.test/index.html");
            await Task.WhenAny(adPageTcs.Task, Task.Delay(5000));
            normalTab.WebView.CoreWebView2.NavigationStarting -= OnSmokeNavStart;
            normalTab.WebView.CoreWebView2.NavigationCompleted -= OnNavDone;
            normalTab.WebView.CoreWebView2.WebResourceRequested -= SmokeHtmlHandler;
            await Task.Delay(350);

            // Trigger click on invisible overlay trap and fake link, then inspect anti-adblock probe state
            var probeJson = await normalTab.WebView.CoreWebView2.ExecuteScriptAsync("""
                (() => {
                    const trap = document.getElementById('overlayTrap');
                    if (trap) trap.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
                    const link = document.getElementById('fakeLink');
                    let linkPrevented = false;
                    if (link) {
                        const ev = new MouseEvent('click', { bubbles: true, cancelable: true });
                        linkPrevented = !link.dispatchEvent(ev);
                    }
                    const bait = document.getElementById('bait');
                    const baitOk = bait ? (bait.offsetHeight > 0 && getComputedStyle(bait).display !== 'none') : false;
                    const trapHidden = trap ? (getComputedStyle(trap).display === 'none') : false;
                    const ippHost = document.getElementById('ippShadowHost');
                    const shadowIppHidden = ippHost ? (getComputedStyle(ippHost).display === 'none') : false;
                    return JSON.stringify({
                        adLoaded: !!window.__adScriptLoaded,
                        adErrored: !!window.__adScriptErrored,
                        burnerIppSurrogateLoaded: !!window.__burnerIppLoaded,
                        hasAdsByGoogle: typeof window.adsbygoogle !== 'undefined',
                        canRunAds: window.canRunAds === true,
                        babNotDetected: !!window.__babNotDetected,
                        babDetected: !!window.__babDetected,
                        baitOk,
                        trapHidden,
                        shadowIppHidden,
                        notifDenied: window.__notifResult === 'denied',
                        linkPrevented
                    });
                })()
                """);
            await Task.Delay(200);
            lines.Add($"STEALTH_PROBE={probeJson}");
            lines.Add($"TAB_COUNT_AFTER_POPUP={_tabs.Count}");
            lines.Add($"ADBLOCK_BLOCKED_COUNT={normalTab.BlockedCount}");

            // 2. Create Incognito tab in the same shared environment and verify IsInPrivateModeEnabled == true
            var incognitoTab = await CreateAndSelectTabAsync("velo://newtab", isIncognito: true);
            lines.Add($"INCOGNITO_INITIALIZED={incognitoTab.IsInitialized}");
            lines.Add($"INCOGNITO_IS_PRIVATE={incognitoTab.WebView?.CoreWebView2?.Profile.IsInPrivateModeEnabled}");

            // 3. Verify background normalTab is collapsed and TrySuspendAsync succeeds
            await Dispatcher.Yield(DispatcherPriority.Background);
            await Task.Delay(250);
            var suspended = await normalTab.WebView.CoreWebView2.TrySuspendAsync();
            normalTab.IsSuspended = suspended;
            lines.Add($"BACKGROUND_TAB_SUSPENDED={suspended}");
            lines.Add($"BACKGROUND_IS_SUSPENDED_PROP={normalTab.WebView.CoreWebView2.IsSuspended}");

            // 4. Measure live memory snapshot (Shell + WebView2 processes)
            var snapshot = ResourceMonitorService.CaptureSnapshot(_sharedEnvironment, includeBreakdown: true);
            lines.Add($"MANAGED_HEAP_MB={GC.GetTotalMemory(false) / (1024.0 * 1024.0):F1}");
            lines.Add($"SHELL_WS_MB={snapshot.ShellWorkingSetBytes / (1024.0 * 1024.0):F1}");
            lines.Add($"SHELL_PRIV_MB={snapshot.ShellPrivateBytes / (1024.0 * 1024.0):F1}");
            lines.Add($"ENGINE_WS_MB={snapshot.EngineWorkingSetBytes / (1024.0 * 1024.0):F1}");
            lines.Add($"ENGINE_PRIV_MB={snapshot.EnginePrivateBytes / (1024.0 * 1024.0):F1}");
            lines.Add($"TOTAL_WS_MB={snapshot.TotalWorkingSetBytes / (1024.0 * 1024.0):F1}");
            lines.Add($"TOTAL_PRIV_MB={snapshot.TotalPrivateBytes / (1024.0 * 1024.0):F1}");
            lines.Add($"ENGINE_PROCESS_COUNT={snapshot.EngineProcessCount}");
            foreach (var b in snapshot.ProcessBreakdown)
            {
                lines.Add($"PROC={b}");
            }

            // 5. Verify Deep-Unload drops background renderer & clicking tab cleanly re-initializes it
            DisposeTabWebView(normalTab);
            normalTab.IsSuspended = true;
            await Task.Delay(600);
            var afterUnloadSnapshot = ResourceMonitorService.CaptureSnapshot(_sharedEnvironment);
            lines.Add($"AFTER_UNLOAD_PROCESS_COUNT={afterUnloadSnapshot.EngineProcessCount}");

            await SelectTabAsync(normalTab);
            lines.Add($"RELOADED_NORMAL_INIT={normalTab.IsInitialized}");

            // 6. Probe live DoH endpoint
            var dohProbe = await DnsProbeService.ProbeDohAsync("https://cloudflare-dns.com/dns-query");
            lines.Add($"DOH_PROBE_SUCCESS={dohProbe.Success}");
            lines.Add($"DOH_PROBE_MSG={dohProbe.Message}");
            lines.Add("SMOKE_STATUS=PASS");
        }
        catch (Exception ex)
        {
            lines.Add("SMOKE_STATUS=FAIL");
            lines.Add($"ERROR={ex}");
        }
        finally
        {
            var dir = Path.GetDirectoryName(reportPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllLines(reportPath, lines);
            Close();
        }
    }

    private async Task RestoreOrCreateInitialTabsAsync()
    {
        if (!_windowIncognitoDefault && _settings.RestoreSessionTabs)
        {
            var saved = SessionStore.Load();
            if (saved.Tabs.Count > 0)
            {
                foreach (var entry in saved.Tabs)
                {
                    var tab = new BrowserTabItem(entry.Url, isIncognito: false)
                    {
                        Title = string.IsNullOrWhiteSpace(entry.Title) ? "Restored Tab" : entry.Title
                    };
                    _tabs.Add(tab);
                }

                var index = Math.Clamp(saved.ActiveIndex, 0, _tabs.Count - 1);
                await SelectTabAsync(_tabs[index]);
                return;
            }
        }

        await CreateAndSelectTabAsync("velo://newtab", _windowIncognitoDefault);
    }

    private Task<CoreWebView2Environment> GetOrCreateEnvironmentAsync()
    {
        if (_sharedEnvironment is not null)
        {
            return Task.FromResult(_sharedEnvironment);
        }

        _sharedEnvironmentTask ??= CreateEnvironmentInternalAsync();
        return _sharedEnvironmentTask;
    }

    private async Task<CoreWebView2Environment> CreateEnvironmentInternalAsync()
    {
        Directory.CreateDirectory(SettingsStore.WebViewUserDataFolder);

        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = DnsConfigService.BuildAdditionalBrowserArguments(_settings),
            EnableTrackingPrevention = true,
            AreBrowserExtensionsEnabled = false,
            IsCustomCrashReportingEnabled = false
        };

        var env = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: SettingsStore.WebViewUserDataFolder,
            options: options);

        _sharedEnvironment = env;
        return env;
    }

    private async Task<BrowserTabItem> CreateAndSelectTabAsync(string initialUrl, bool isIncognito, bool select = true)
    {
        var tab = new BrowserTabItem(initialUrl, isIncognito);
        _tabs.Add(tab);

        if (select)
        {
            await SelectTabAsync(tab);
        }

        return tab;
    }

    private async Task SelectTabAsync(BrowserTabItem tab)
    {
        if (_isClosing) return;

        if (StudioSettingsOverlay.Visibility == Visibility.Visible)
        {
            CloseSettingsView();
        }

        if (_activeTab is not null && _activeTab != tab)
        {
            _activeTab.IsSelected = false;
            _activeTab.LastActiveUtc = DateTime.UtcNow;
            if (_activeTab.WebView is not null)
            {
                _activeTab.WebView.Visibility = Visibility.Collapsed;
            }
        }

        _activeTab = tab;
        tab.IsSelected = true;
        tab.LastActiveUtc = DateTime.UtcNow;
        tab.IsSuspended = false;

        ApplyHeaderTheme(tab.IsIncognito);
        UpdateToolbarFromTab(tab);

        if (tab.WebView is not null)
        {
            tab.WebView.Visibility = Visibility.Visible;
        }

        await EnsureTabWebViewInitializedAsync(tab);

        if (tab == _activeTab && tab.WebView is not null)
        {
            tab.WebView.Visibility = Visibility.Visible;
            UpdateToolbarFromTab(tab);
        }
    }

    private async Task EnsureTabWebViewInitializedAsync(BrowserTabItem tab)
    {
        if (tab.IsInitialized || tab.IsInitializing || _isClosing)
        {
            return;
        }

        tab.IsInitializing = true;
        try
        {
            var env = await GetOrCreateEnvironmentAsync();
            if (_isClosing || !_tabs.Contains(tab))
            {
                return;
            }

            var webView = new WebView2
            {
                DefaultBackgroundColor = ThemeService.Resolve(_settings.ThemeId, tab.IsIncognito).IsDark
                    ? System.Drawing.Color.FromArgb(255, 11, 11, 12)
                    : System.Drawing.Color.FromArgb(255, 244, 243, 238),
                Visibility = tab == _activeTab ? Visibility.Visible : Visibility.Collapsed
            };

            tab.WebView = webView;
            WebViewHostGrid.Children.Add(webView);

            var controllerOptions = env.CreateCoreWebView2ControllerOptions();
            controllerOptions.ProfileName = "Default";
            controllerOptions.IsInPrivateModeEnabled = tab.IsIncognito;

            await webView.EnsureCoreWebView2Async(env, controllerOptions);

            if (_isClosing || !_tabs.Contains(tab))
            {
                DisposeTabWebView(tab);
                return;
            }

            var core = webView.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = !tab.IsIncognito;
            core.Settings.AreBrowserAcceleratorKeysEnabled = true;
            core.Settings.AreDefaultContextMenusEnabled = true;

            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);

            core.WebResourceRequested += (s, args) => Core_WebResourceRequested(tab, args);
            core.NavigationStarting += (s, args) => Core_NavigationStarting(tab, args);
            core.NavigationCompleted += (s, args) => Core_NavigationCompleted(tab, args);
            core.SourceChanged += (s, args) => Core_SourceChanged(tab);
            core.DocumentTitleChanged += (s, args) => Core_DocumentTitleChanged(tab);
            core.HistoryChanged += (s, args) => Core_HistoryChanged(tab);
            core.NewWindowRequested += (s, args) => Core_NewWindowRequested(tab, args);
            core.PermissionRequested += (s, args) => Core_PermissionRequested(tab, args);
            core.DownloadStarting += (s, args) => Core_DownloadStarting(tab, args);
            core.WebMessageReceived += (s, args) => Core_WebMessageReceived(tab, args);
            core.FaviconChanged += (s, args) => _ = Core_FaviconChangedAsync(tab);
            core.IsDocumentPlayingAudioChanged += (s, args) =>
            {
                tab.IsAudioPlaying = core.IsDocumentPlayingAudio;
            };
            core.IsMutedChanged += (s, args) =>
            {
                tab.IsMuted = core.IsMuted;
            };

            tab.IsInitialized = true;
            await RefreshTabStealthScriptAsync(tab);
            NavigateTabToUrl(tab, tab.Url);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to initialize WebView2 tab: {ex.Message}",
                "VeloBrowser Engine Error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            tab.IsInitializing = false;
        }
    }

    private void Core_WebResourceRequested(BrowserTabItem tab, CoreWebView2WebResourceRequestedEventArgs args)
    {
        if (_sharedEnvironment is null || !Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var reqUri))
        {
            return;
        }

        // Serve virtual Home Page cleanly over a synthetic HTTPS origin so DOM & WebMessage IPC work reliably
        if (reqUri.Host.Equals("velo.newtab", StringComparison.OrdinalIgnoreCase))
        {
            if (args.ResourceContext == CoreWebView2WebResourceContext.Document)
            {
                var html = StartPageGenerator.BuildHtml(_settings, tab.IsIncognito);
                var bytes = System.Text.Encoding.UTF8.GetBytes(html);
                args.Response = _sharedEnvironment.CreateWebResourceResponse(
                    new MemoryStream(bytes, writable: false),
                    200,
                    "OK",
                    "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\n");
            }
            else
            {
                args.Response = _sharedEnvironment.CreateWebResourceResponse(
                    new MemoryStream([], writable: false),
                    204,
                    "No Content",
                    "Cache-Control: no-store\r\n");
            }
            return;
        }

        if (!_settings.AdBlockEnabled)
        {
            return;
        }

        Uri? pageUri = null;
        if (!string.IsNullOrWhiteSpace(tab.Url) && !IsNewTabUrl(tab.Url))
        {
            Uri.TryCreate(tab.Url, UriKind.Absolute, out pageUri);
        }

        var isMainDoc = args.ResourceContext == CoreWebView2WebResourceContext.Document;
        if (_adBlockEngine.ShouldBlock(reqUri, pageUri, isMainDoc))
        {
            // Return stealth 200 OK surrogate instead of 403 so anti-adblock error/status checks fail to detect blocking
            args.Response = _adBlockEngine.CreateStealthResponse(_sharedEnvironment, reqUri, args.ResourceContext);

            tab.BlockedCount++;
            if (tab == _activeTab)
            {
                UpdateAdBlockBadge(tab);
            }
        }
    }

    private void Core_NavigationStarting(BrowserTabItem tab, CoreWebView2NavigationStartingEventArgs args)
    {
        if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var navUri))
        {
            if (navUri.Host.Equals("velo.newtab", StringComparison.OrdinalIgnoreCase))
            {
                if (TryExtractQueryParam(navUri.Query, "q", out var queryText) && !string.IsNullOrWhiteSpace(queryText))
                {
                    args.Cancel = true;
                    var target = SearchEngineService.ResolveInputToUrl(queryText, _settings);
                    NavigateTabToUrl(tab, target);
                    return;
                }
            }
            else if (_settings.AdBlockEnabled && _settings.BlockInPagePushAndPopups)
            {
                Uri? currentPageUri = null;
                if (!string.IsNullOrWhiteSpace(tab.Url) && !IsNewTabUrl(tab.Url))
                {
                    Uri.TryCreate(tab.Url, UriKind.Absolute, out currentPageUri);
                }

                if (_adBlockEngine.ShouldBlockNavigationRedirect(
                        navUri,
                        currentPageUri,
                        args.IsUserInitiated,
                        args.IsRedirected,
                        tab.AllowOnceHost))
                {
                    args.Cancel = true;
                    tab.BlockedCount++;
                    tab.PendingBlockedRedirectUrl = args.Uri;
                    if (tab == _activeTab)
                    {
                        UpdateAdBlockBadge(tab);
                        ShowRedirectNotice($"🛡 Blocked fake link / ad redirect to {navUri.Host}", allowOnceVisible: true);
                    }
                    return;
                }

                if (!string.IsNullOrEmpty(tab.AllowOnceHost) &&
                    navUri.Host.Equals(tab.AllowOnceHost, StringComparison.OrdinalIgnoreCase))
                {
                    tab.AllowOnceHost = null;
                }
            }
        }

        tab.PendingBlockedRedirectUrl = null;
        if (tab == _activeTab)
        {
            HideRedirectNotice();
        }

        tab.IsLoading = true;
        tab.IsSuspended = false;

        if (!args.Uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) &&
            !args.Uri.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            tab.BlockedCount = 0;
        }

        if (tab == _activeTab)
        {
            UpdateToolbarFromTab(tab);
        }
    }

    private static bool TryExtractQueryParam(string? query, string key, out string value)
    {
        value = string.Empty;
        if (string.IsNullOrWhiteSpace(query)) return false;
        var span = query.StartsWith('?') ? query[1..] : query;
        foreach (var pair in span.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            if (eq <= 0) continue;
            var k = Uri.UnescapeDataString(pair[..eq].Replace('+', ' '));
            if (k.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                value = Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
                return true;
            }
        }
        return false;
    }

    private void Core_NavigationCompleted(BrowserTabItem tab, CoreWebView2NavigationCompletedEventArgs args)
    {
        tab.IsLoading = false;
        if (tab == _activeTab)
        {
            UpdateToolbarFromTab(tab);
        }
    }

    private void Core_SourceChanged(BrowserTabItem tab)
    {
        if (tab.WebView?.CoreWebView2 is not { } core) return;
        var source = core.Source;

        // Normalize virtual Home Page origin back to display alias velo://newtab
        if (IsNewTabUrl(source) ||
            (source.Equals("about:blank", StringComparison.OrdinalIgnoreCase) && IsNewTabUrl(tab.Url)))
        {
            tab.Url = NewTabAlias;
            if (tab == _activeTab)
            {
                UpdateToolbarFromTab(tab);
            }
            return;
        }

        tab.Url = source;
        if (tab == _activeTab)
        {
            UpdateToolbarFromTab(tab);
        }
    }

    private void Core_DocumentTitleChanged(BrowserTabItem tab)
    {
        if (tab.WebView?.CoreWebView2 is not { } core) return;
        if (IsNewTabUrl(tab.Url))
        {
            tab.Title = tab.IsIncognito ? "Incognito Tab" : "New Tab";
            return;
        }

        tab.Title = core.DocumentTitle;
        if (tab == _activeTab)
        {
            Title = $"{tab.Title} — VeloBrowser";
        }
    }

    private void Core_HistoryChanged(BrowserTabItem tab)
    {
        if (tab.WebView?.CoreWebView2 is not { } core) return;
        tab.CanGoBack = core.CanGoBack;
        tab.CanGoForward = core.CanGoForward;
        if (tab == _activeTab)
        {
            BackButton.IsEnabled = tab.CanGoBack;
            ForwardButton.IsEnabled = tab.CanGoForward;
        }
    }

    private void Core_NewWindowRequested(BrowserTabItem sourceTab, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;

        if (_settings.AdBlockEnabled && _settings.BlockInPagePushAndPopups)
        {
            Uri? targetUri = null;
            if (!string.IsNullOrWhiteSpace(args.Uri))
            {
                Uri.TryCreate(args.Uri, UriKind.Absolute, out targetUri);
            }

            Uri? pageUri = null;
            if (!string.IsNullOrWhiteSpace(sourceTab.Url) && !IsNewTabUrl(sourceTab.Url))
            {
                Uri.TryCreate(sourceTab.Url, UriKind.Absolute, out pageUri);
            }

            if (_adBlockEngine.ShouldBlockPopup(targetUri, pageUri, args.IsUserInitiated))
            {
                sourceTab.BlockedCount++;
                sourceTab.PendingBlockedRedirectUrl = targetUri?.AbsoluteUri;
                if (sourceTab == _activeTab)
                {
                    UpdateAdBlockBadge(sourceTab);
                    var label = targetUri?.Host is { Length: > 0 } h ? h : "script popup";
                    ShowRedirectNotice($"🛡 Blocked popup ({label})", allowOnceVisible: targetUri is not null);
                }
                return;
            }
        }

        if (!string.IsNullOrWhiteSpace(args.Uri))
        {
            _ = CreateAndSelectTabAsync(args.Uri, sourceTab.IsIncognito);
        }
    }

    private void Core_PermissionRequested(BrowserTabItem tab, CoreWebView2PermissionRequestedEventArgs args)
    {
        if (!_settings.AdBlockEnabled || !_settings.BlockInPagePushAndPopups) return;

        if (args.PermissionKind == CoreWebView2PermissionKind.Notifications)
        {
            Uri? pageUri = null;
            if (!string.IsNullOrWhiteSpace(tab.Url))
            {
                Uri.TryCreate(tab.Url, UriKind.Absolute, out pageUri);
            }

            if (pageUri is null || !_adBlockEngine.IsSiteAllowlisted(pageUri.Host))
            {
                args.State = CoreWebView2PermissionState.Deny;
                args.Handled = true;
                tab.BlockedCount++;
                if (tab == _activeTab)
                {
                    UpdateAdBlockBadge(tab);
                }
            }
        }
    }

    private void Core_DownloadStarting(BrowserTabItem tab, CoreWebView2DownloadStartingEventArgs args)
    {
        var originalFileName = Path.GetFileName(args.ResultFilePath);
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            originalFileName = "download.bin";
        }

        var targetFolder = string.IsNullOrWhiteSpace(_settings.DownloadDirectory)
            ? SettingsStore.GetDefaultDownloadDirectory()
            : _settings.DownloadDirectory;
        Directory.CreateDirectory(targetFolder);

        var targetPath = EnsureUniqueFilePath(Path.Combine(targetFolder, originalFileName));

        if (_settings.PromptDownloadLocation)
        {
            var dialog = new SaveFileDialog
            {
                InitialDirectory = targetFolder,
                FileName = originalFileName,
                Title = "Save Download As"
            };

            if (dialog.ShowDialog(this) != true)
            {
                args.Cancel = true;
                return;
            }

            targetPath = dialog.FileName;
        }

        args.ResultFilePath = targetPath;
        args.Handled = true;

        var item = new DownloadItemModel(
            Path.GetFileName(targetPath),
            args.DownloadOperation.Uri,
            targetPath,
            tab.IsIncognito,
            args.DownloadOperation);

        _downloads.Insert(0, item);
        UpdateDownloadsIndicators();
        OpenSidePanel(DownloadsPanel);
    }

    private void Core_WebMessageReceived(BrowserTabItem tab, CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            using var doc = JsonDocument.Parse(args.TryGetWebMessageAsString());
            if (!doc.RootElement.TryGetProperty("type", out var typeProp))
            {
                return;
            }

            var msgType = typeProp.GetString();
            var root = doc.RootElement;
            if (msgType == "navigate" &&
                IsNewTabUrl(tab.Url) &&
                root.TryGetProperty("input", out var inputProp))
            {
                var target = SearchEngineService.ResolveInputToUrl(inputProp.GetString(), _settings);
                NavigateTabToUrl(tab, target);
            }
            else if (msgType == "add-favorite" && IsNewTabUrl(tab.Url))
            {
                var title = root.TryGetProperty("title", out var t) ? t.GetString() : null;
                var url = root.TryGetProperty("url", out var u) ? u.GetString() : null;
                var tag = root.TryGetProperty("tag", out var tg) ? tg.GetString() : null;
                var glass = root.TryGetProperty("glassColorId", out var g) ? g.GetString() : null;

                if (FavoritesService.TryAddFavorite(_settings, title, url, tag, glass, out _, out var error))
                {
                    SaveSettingsIfNotSmoke();
                    RefreshSettingsDynamicLists();
                    SyncFavoritesToAllHomeTabs();
                }
                else
                {
                    _ = SyncFavoritesToHomeTabAsync(tab, error);
                }
            }
            else if (msgType == "update-favorite" && IsNewTabUrl(tab.Url))
            {
                var id = root.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                var title = root.TryGetProperty("title", out var t) ? t.GetString() : null;
                var url = root.TryGetProperty("url", out var u) ? u.GetString() : null;
                var tag = root.TryGetProperty("tag", out var tg) ? tg.GetString() : null;
                var glass = root.TryGetProperty("glassColorId", out var g) ? g.GetString() : null;

                if (FavoritesService.TryUpdateFavorite(_settings, id, title, url, tag, glass, out var error))
                {
                    SaveSettingsIfNotSmoke();
                    RefreshSettingsDynamicLists();
                    SyncFavoritesToAllHomeTabs();
                }
                else
                {
                    _ = SyncFavoritesToHomeTabAsync(tab, error);
                }
            }
            else if (msgType == "remove-favorite" && IsNewTabUrl(tab.Url))
            {
                var id = root.TryGetProperty("id", out var idP) ? idP.GetString() : null;
                if (FavoritesService.RemoveFavorite(_settings, id))
                {
                    SaveSettingsIfNotSmoke();
                    RefreshSettingsDynamicLists();
                    SyncFavoritesToAllHomeTabs();
                }
            }
            else if (msgType == "reset-favorites" && IsNewTabUrl(tab.Url))
            {
                FavoritesService.ResetDefaults(_settings);
                SaveSettingsIfNotSmoke();
                RefreshSettingsDynamicLists();
                SyncFavoritesToAllHomeTabs();
            }
            else if (msgType == "adblock-blocked")
            {
                tab.BlockedCount++;
                if (tab == _activeTab)
                {
                    UpdateAdBlockBadge(tab);
                }
            }
        }
        catch
        {
            // Ignore malformed messages.
        }
    }

    private async Task Core_FaviconChangedAsync(BrowserTabItem tab)
    {
        if (tab.WebView?.CoreWebView2 is not { } core) return;
        try
        {
            if (string.IsNullOrEmpty(core.FaviconUri))
            {
                tab.Favicon = null;
                return;
            }

            using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (stream is null || stream.Length == 0)
            {
                return;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 16;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            tab.Favicon = bitmap;
        }
        catch
        {
            // Favicon fetch failure is non-critical.
        }
    }

    private void NavigateTabToUrl(BrowserTabItem tab, string url)
    {
        var isNewTab = IsNewTabUrl(url);
        tab.Url = isNewTab ? NewTabAlias : url;
        tab.IsSuspended = false;
        tab.LastActiveUtc = DateTime.UtcNow;

        if (tab == _activeTab)
        {
            UpdateToolbarFromTab(tab);
        }

        if (tab.WebView?.CoreWebView2 is not { } core)
        {
            return;
        }

        if (isNewTab)
        {
            tab.Favicon = null;
            tab.Title = tab.IsIncognito ? "Incognito Tab" : "New Tab";
            core.Navigate(NewTabVirtualOriginUrl);
            return;
        }

        core.Navigate(url);
    }

    private void CloseTab(BrowserTabItem tab)
    {
        var index = _tabs.IndexOf(tab);
        if (index < 0) return;

        if (!tab.IsIncognito &&
            !string.IsNullOrWhiteSpace(tab.Url) &&
            !IsNewTabUrl(tab.Url))
        {
            _closedNormalTabUrls.Push(tab.Url);
        }

        _tabs.RemoveAt(index);
        DisposeTabWebView(tab);

        if (_tabs.Count == 0)
        {
            Close();
            return;
        }

        if (tab == _activeTab)
        {
            var nextIndex = Math.Clamp(index - 1, 0, _tabs.Count - 1);
            _ = SelectTabAsync(_tabs[nextIndex]);
        }
    }

    private void DisposeTabWebView(BrowserTabItem tab)
    {
        if (tab.WebView is not null)
        {
            if (tab.WebView.CoreWebView2 is { } core && !string.IsNullOrEmpty(tab.StealthScriptId))
            {
                try { core.RemoveScriptToExecuteOnDocumentCreated(tab.StealthScriptId); } catch { }
                tab.StealthScriptId = null;
            }
            WebViewHostGrid.Children.Remove(tab.WebView);
            tab.WebView.Dispose();
            tab.WebView = null;
            tab.IsInitialized = false;
        }
    }

    private async Task RefreshTabStealthScriptAsync(BrowserTabItem tab)
    {
        if (tab.WebView?.CoreWebView2 is not { } core)
        {
            return;
        }

        if (!string.IsNullOrEmpty(tab.StealthScriptId))
        {
            try { core.RemoveScriptToExecuteOnDocumentCreated(tab.StealthScriptId); } catch { }
            tab.StealthScriptId = null;
        }

        if (_settings.AdBlockEnabled)
        {
            var script = _adBlockEngine.BuildStealthPreScript(
                _settings.AdBlockEnabled,
                _settings.CosmeticAdBlockEnabled,
                _settings.BlockInPagePushAndPopups);
            tab.StealthScriptId = await core.AddScriptToExecuteOnDocumentCreatedAsync(script);
        }
    }

    private async void RefreshAllTabsStealthScriptsAsync()
    {
        foreach (var tab in _tabs.ToList())
        {
            if (tab.IsInitialized)
            {
                try { await RefreshTabStealthScriptAsync(tab); } catch { }
            }
        }
    }

    private void ShowRedirectNotice(string message, bool allowOnceVisible)
    {
        RedirectNoticeText.Text = message;
        AllowRedirectOnceButton.Visibility = allowOnceVisible ? Visibility.Visible : Visibility.Collapsed;
        RedirectNoticeBar.Visibility = Visibility.Visible;
    }

    private void HideRedirectNotice()
    {
        RedirectNoticeBar.Visibility = Visibility.Collapsed;
    }

    private void AllowRedirectOnce_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab is null || string.IsNullOrWhiteSpace(_activeTab.PendingBlockedRedirectUrl))
        {
            HideRedirectNotice();
            return;
        }

        var url = _activeTab.PendingBlockedRedirectUrl;
        _activeTab.PendingBlockedRedirectUrl = null;
        HideRedirectNotice();

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            _activeTab.AllowOnceHost = uri.Host;
            NavigateTabToUrl(_activeTab, uri.AbsoluteUri);
        }
    }

    private void DismissRedirectNotice_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab is not null)
        {
            _activeTab.PendingBlockedRedirectUrl = null;
        }

        HideRedirectNotice();
    }

    private void CycleTab(int delta)
    {
        if (_tabs.Count <= 1 || _activeTab is null) return;
        var current = _tabs.IndexOf(_activeTab);
        var next = (current + delta + _tabs.Count) % _tabs.Count;
        _ = SelectTabAsync(_tabs[next]);
    }

    private async void EcoMaintenanceTimer_Tick(object? sender, EventArgs e)
    {
        if (_isClosing) return;

        if (_settings.EcoModeEnabled && _settings.TabSleepTimeoutSeconds > 0)
        {
            var sleepCutoff = DateTime.UtcNow.AddSeconds(-_settings.TabSleepTimeoutSeconds);
            var deepUnloadCutoff = DateTime.UtcNow.AddSeconds(-Math.Max(300, _settings.TabSleepTimeoutSeconds * 5));

            foreach (var tab in _tabs.ToList())
            {
                if (tab == _activeTab || !tab.IsInitialized || tab.IsAudioPlaying || HasActiveDownload())
                {
                    continue;
                }

                if (_settings.DeepUnloadEnabled &&
                    !tab.IsIncognito &&
                    tab.IsSuspended &&
                    tab.LastActiveUtc < deepUnloadCutoff &&
                    tab.WebView is { Visibility: Visibility.Collapsed })
                {
                    DisposeTabWebView(tab);
                    tab.IsSuspended = true;
                    continue;
                }

                if (!tab.IsSuspended &&
                    tab.LastActiveUtc < sleepCutoff &&
                    tab.WebView is { Visibility: Visibility.Collapsed, CoreWebView2: { IsSuspended: false } core })
                {
                    await SuspendTabSafeAsync(tab, core);
                }
            }
        }

        var snapshot = ResourceMonitorService.CaptureSnapshot(_sharedEnvironment);
        UpdateDnsEcoBanner(snapshot);
    }

    private async Task SuspendTabSafeAsync(BrowserTabItem tab, CoreWebView2 core)
    {
        try
        {
            if (tab.WebView is { Visibility: Visibility.Collapsed } && !core.IsSuspended)
            {
                var ok = await core.TrySuspendAsync();
                if (ok)
                {
                    tab.IsSuspended = true;
                }
            }
        }
        catch (COMException)
        {
            // WebView may have transitioned visibility concurrently; safe to ignore.
        }
    }

    private bool HasActiveDownload() => _downloads.Any(static d => d.IsInProgress);

    private void UpdateToolbarFromTab(BrowserTabItem tab)
    {
        BackButton.IsEnabled = tab.CanGoBack;
        ForwardButton.IsEnabled = tab.CanGoForward;
        ReloadStopButton.Content = tab.IsLoading ? "✕" : "↻";
        LoadProgressBar.Visibility = tab.IsLoading ? Visibility.Visible : Visibility.Collapsed;

        if (!AddressTextBox.IsKeyboardFocusWithin)
        {
            AddressTextBox.Text = IsNewTabUrl(tab.Url)
                ? string.Empty
                : tab.Url;
        }

        Title = tab.IsIncognito
            ? $"{tab.Title} (Incognito) — VeloBrowser"
            : $"{tab.Title} — VeloBrowser";

        if (string.IsNullOrEmpty(tab.PendingBlockedRedirectUrl))
        {
            HideRedirectNotice();
        }

        UpdateAdBlockBadge(tab);
    }

    private void UpdateAdBlockBadge(BrowserTabItem tab)
    {
        var theme = ThemeService.Resolve(_settings.ThemeId, tab.IsIncognito);

        if (!_settings.AdBlockEnabled)
        {
            AdBlockStatusText.Text = "🛡 OFF";
            AdBlockButton.Background = ThemeService.CreateBrush(theme.IsDark ? "#262626" : "#E5E2D9");
            AdBlockButton.BorderBrush = ThemeService.CreateBrush(theme.BorderHex);
            AdBlockButton.Foreground = ThemeService.CreateBrush(theme.MutedTextHex);
            return;
        }

        var allowlisted = Uri.TryCreate(tab.Url, UriKind.Absolute, out var uri) &&
                          _adBlockEngine.IsSiteAllowlisted(uri.Host);

        if (allowlisted)
        {
            AdBlockStatusText.Text = "🛡 PAUSED";
            AdBlockButton.Background = ThemeService.CreateBrush(theme.IsDark ? "#3F260B" : "#FEF3C7");
            AdBlockButton.BorderBrush = ThemeService.CreateBrush("#D97706");
            AdBlockButton.Foreground = ThemeService.CreateBrush(theme.IsDark ? "#FDE68A" : "#92400E");
        }
        else
        {
            AdBlockStatusText.Text = $"🛡 {tab.BlockedCount}";
            AdBlockButton.Background = ThemeService.CreateBrush(theme.IsDark ? "#0D3320" : "#DCFCE7");
            AdBlockButton.BorderBrush = ThemeService.CreateBrush("#1D9E4A");
            AdBlockButton.Foreground = ThemeService.CreateBrush(theme.IsDark ? "#86EFAC" : "#14532D");
        }
    }

    private void UpdateSearchEngineBadge()
    {
        var engine = SearchEngineService.ResolveSelectedEngine(_settings);
        SearchEngineBadgeText.Text = engine.BadgeText;
    }

    private void UpdateDnsEcoBanner(MemorySnapshot? snapshot)
    {
        var dns = DnsConfigService.GetShortDisplayLabel(_settings).ToUpperInvariant();
        if (snapshot is null)
        {
            DnsEcoStatusText.Text = dns;
            return;
        }

        var totalMb = snapshot.TotalWorkingSetBytes / (1024 * 1024);
        var privMb = snapshot.TotalPrivateBytes / (1024 * 1024);
        DnsEcoStatusText.Text = $"{dns} · {privMb} MB";

        if (StudioSettingsOverlay.Visibility == Visibility.Visible)
        {
            var shellPrivMb = snapshot.ShellPrivateBytes / (1024 * 1024);
            var enginePrivMb = snapshot.EnginePrivateBytes / (1024 * 1024);
            RamDetailText.Text = $"Private: {privMb} MB (WS {totalMb} MB) · Shell {shellPrivMb} MB + {snapshot.EngineProcessCount} WebView2 proc {enginePrivMb} MB";
        }
    }

    private void SaveSettingsIfNotSmoke()
    {
        if (_smokeReportPath is null)
        {
            SettingsStore.Save(_settings);
        }
    }

    private void UpdateDownloadsIndicators()
    {
        NoDownloadsHint.Visibility = _downloads.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var activeCount = _downloads.Count(static d => d.IsInProgress);
        DownloadsButtonText.Text = activeCount > 0 ? $"[ ⬇ {activeCount} ]" : "[ ⬇ ]";
    }

    private void ApplyHeaderTheme(bool isIncognito)
    {
        var preset = ThemeService.Resolve(_settings.ThemeId, isIncognito);
        ThemeService.ApplyWindowResources(Resources, preset);
        BrandBadgeText.Text = isIncognito ? "[ 🕵 INCOGNITO ]" : "[ VELO ]";
        if (_activeTab is not null)
        {
            UpdateAdBlockBadge(_activeTab);
        }
    }

    private void InitializeSettingsUi()
    {
        _suppressSettingsEvents = true;
        try
        {
            StartupAnimationCheckBox.IsChecked = _settings.EnableStartupAnimation;
            StartIncognitoDefaultCheckBox.IsChecked = _settings.StartIncognitoByDefault;
            EcoModeCheckBox.IsChecked = _settings.EcoModeEnabled;
            DeepUnloadCheckBox.IsChecked = _settings.DeepUnloadEnabled;
            AdBlockEnabledCheckBox.IsChecked = _settings.AdBlockEnabled;
            BlockIppPopupsCheckBox.IsChecked = _settings.BlockInPagePushAndPopups;
            CosmeticAdBlockCheckBox.IsChecked = _settings.CosmeticAdBlockEnabled;
            AutoUpdateFiltersCheckBox.IsChecked = _settings.AutoUpdateFilterLists;
            PromptDownloadCheckBox.IsChecked = _settings.PromptDownloadLocation;
            RestoreTabsCheckBox.IsChecked = _settings.RestoreSessionTabs;
            DownloadFolderTextBox.Text = _settings.DownloadDirectory;
            DownloadFolderFooter.Text = $"Saving to: {_settings.DownloadDirectory}";
            AdBlockRuleCountText.Text = $"Rules loaded: {_adBlockEngine.RuleCount:N0}";
            if (_settings.LastFilterUpdateUtc is not null)
            {
                FilterSyncStatusText.Text = $"Last synced: {_settings.LastFilterUpdateUtc.Value.ToLocalTime():g}";
            }

            foreach (ComboBoxItem item in SleepTimeoutCombo.Items)
            {
                if (item.Tag?.ToString() == _settings.TabSleepTimeoutSeconds.ToString())
                {
                    SleepTimeoutCombo.SelectedItem = item;
                    break;
                }
            }

            foreach (ComboBoxItem item in DnsModeCombo.Items)
            {
                if (item.Tag?.ToString() == _settings.DnsMode.ToString())
                {
                    DnsModeCombo.SelectedItem = item;
                    break;
                }
            }

            DnsProviderCombo.ItemsSource = DnsConfigService.Presets;
            DnsProviderCombo.SelectedValue = _settings.DnsProviderId;
            CustomDnsTextBox.Text = _settings.CustomDnsInput;
            CustomDnsTextBox.IsEnabled = string.Equals(_settings.DnsProviderId, "custom", StringComparison.OrdinalIgnoreCase);

            RefreshSearchEngineCollections();
            RefreshSettingsDynamicLists();

            ThemeCombo.ItemsSource = ThemeService.Presets;
            ThemeCombo.SelectedValue = _settings.ThemeId;
        }
        finally
        {
            _suppressSettingsEvents = false;
        }
    }

    private void RefreshSearchEngineCollections()
    {
        var engines = SearchEngineService.GetAllEngines(_settings);
        SearchEngineSettingsCombo.ItemsSource = engines;
        SearchEngineSettingsCombo.SelectedValue = _settings.SelectedSearchEngineId;
        SearchEnginePopupList.ItemsSource = engines;
    }

    private void RefreshSettingsDynamicLists()
    {
        FavoritesService.EnsureFavoritesInitialized(_settings);
        CustomEnginesListControl.ItemsSource = _settings.CustomSearchEngines.ToList();
        SettingsFavoritesListControl.ItemsSource = _settings.Favorites!.ToList();

        var allowlist = _adBlockEngine.GetAllowlistSnapshot()
            .OrderBy(static h => h, StringComparer.OrdinalIgnoreCase)
            .ToList();
        AllowlistItemsControl.ItemsSource = allowlist;
        AllowlistEmptyHint.Visibility = allowlist.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SyncFavoritesToAllHomeTabs()
    {
        foreach (var tab in _tabs.ToList())
        {
            if (tab.IsInitialized && IsNewTabUrl(tab.Url))
            {
                _ = SyncFavoritesToHomeTabAsync(tab, null);
            }
        }
    }

    private async Task SyncFavoritesToHomeTabAsync(BrowserTabItem tab, string? error)
    {
        if (tab.WebView?.CoreWebView2 is not { } core || !IsNewTabUrl(tab.Url))
        {
            return;
        }

        var favorites = FavoritesService.EnsureFavoritesInitialized(_settings);
        var json = JsonSerializer.Serialize(favorites, CamelCaseJsonOptions);
        var errJson = error is null ? "null" : JsonSerializer.Serialize(error);
        try
        {
            await core.ExecuteScriptAsync($"if (window.__veloSyncFavorites) window.__veloSyncFavorites({json}, {errJson});");
        }
        catch
        {
            // Ignore if tab navigated away concurrently.
        }
    }

    private void OpenSidePanel(UIElement panel)
    {
        if (StudioSettingsOverlay.Visibility == Visibility.Visible)
        {
            CloseSettingsView();
        }

        DownloadsPanel.Visibility = panel == DownloadsPanel ? Visibility.Visible : Visibility.Collapsed;
        SidePanelColumn.Width = new GridLength(360);
    }

    private void ToggleSidePanel(UIElement panel)
    {
        if (SidePanelColumn.Width.Value > 0 && panel.Visibility == Visibility.Visible)
        {
            SidePanelColumn.Width = new GridLength(0);
            DownloadsPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            OpenSidePanel(panel);
        }
    }

    private void OpenSettingsView(RadioButton? initialNav = null)
    {
        if (SidePanelColumn.Width.Value > 0)
        {
            SidePanelColumn.Width = new GridLength(0);
            DownloadsPanel.Visibility = Visibility.Collapsed;
        }

        // Hide HwndHost WebView surface so Win32 airspace never clips the Studio Settings overlay
        WebViewHostGrid.Visibility = Visibility.Collapsed;
        StudioSettingsOverlay.Visibility = Visibility.Visible;

        RefreshSettingsDynamicLists();
        UpdateDnsEcoBanner(ResourceMonitorService.CaptureSnapshot(_sharedEnvironment));

        if (initialNav is not null)
        {
            if (initialNav.IsChecked == true)
            {
                ShowSettingsSectionForNav(initialNav);
            }
            else
            {
                initialNav.IsChecked = true;
            }
        }

        if (_settings.EnableStartupAnimation && _smokeReportPath is null)
        {
            StudioSettingsOverlay.Opacity = 0;
            SettingsSlideTransform.Y = 16;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            StudioSettingsOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            SettingsSlideTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        }
        else
        {
            StudioSettingsOverlay.BeginAnimation(OpacityProperty, null);
            SettingsSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            StudioSettingsOverlay.Opacity = 1;
            SettingsSlideTransform.Y = 0;
        }
    }

    private void CloseSettingsView()
    {
        StudioSettingsOverlay.Visibility = Visibility.Collapsed;
        WebViewHostGrid.Visibility = Visibility.Visible;
    }

    private void CloseSettingsView_Click(object sender, RoutedEventArgs e) => CloseSettingsView();

    private void SettingsNav_Checked(object sender, RoutedEventArgs e)
    {
        if (SecAppearance is null || SectionSlideTransform is null || SettingsSectionHost is null)
        {
            return;
        }

        if (sender is RadioButton nav)
        {
            ShowSettingsSectionForNav(nav);
        }
    }

    private void ShowSettingsSectionForNav(RadioButton nav)
    {
        SecAppearance.Visibility = nav == NavAppearanceBtn ? Visibility.Visible : Visibility.Collapsed;
        SecSearch.Visibility = nav == NavSearchBtn ? Visibility.Visible : Visibility.Collapsed;
        SecShield.Visibility = nav == NavShieldBtn ? Visibility.Visible : Visibility.Collapsed;
        SecDns.Visibility = nav == NavDnsBtn ? Visibility.Visible : Visibility.Collapsed;
        SecEco.Visibility = nav == NavEcoBtn ? Visibility.Visible : Visibility.Collapsed;
        SecDownloads.Visibility = nav == NavDownloadsBtn ? Visibility.Visible : Visibility.Collapsed;

        if (nav == NavEcoBtn)
        {
            UpdateDnsEcoBanner(ResourceMonitorService.CaptureSnapshot(_sharedEnvironment));
        }

        if (_settings.EnableStartupAnimation && _smokeReportPath is null)
        {
            SettingsSectionHost.Opacity = 0.35;
            SectionSlideTransform.Y = 10;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            SettingsSectionHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            SectionSlideTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        }
    }

    private static string EnsureUniqueFilePath(string path)
    {
        if (!File.Exists(path)) return path;

        var dir = Path.GetDirectoryName(path) ?? string.Empty;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);

        for (var i = 1; i < 1000; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(dir, $"{name}_{Guid.NewGuid():N}{ext}");
    }

    private void LaunchNewIncognitoWindow()
    {
        var exePath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exePath))
        {
            Process.Start(new ProcessStartInfo(exePath, "--incognito") { UseShellExecute = true });
        }
    }

    private void ReloadOrStopActiveTab()
    {
        if (_activeTab?.WebView?.CoreWebView2 is not { } core) return;
        if (_activeTab.IsLoading)
        {
            core.Stop();
        }
        else if (IsNewTabUrl(_activeTab.Url))
        {
            NavigateTabToUrl(_activeTab, NewTabAlias);
        }
        else
        {
            core.Reload();
        }
    }

    // --- UI EVENT HANDLERS ---

    private void TabPill_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: BrowserTabItem tab })
        {
            _ = SelectTabAsync(tab);
        }
    }

    private void TabPill_MiddleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && sender is FrameworkElement { DataContext: BrowserTabItem tab })
        {
            e.Handled = true;
            CloseTab(tab);
        }
    }

    private void TabStatusGlyph_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { Tag: BrowserTabItem tab } && tab.WebView?.CoreWebView2 is { } core)
        {
            if (tab.IsAudioPlaying || tab.IsMuted)
            {
                core.IsMuted = !core.IsMuted;
                tab.IsMuted = core.IsMuted;
            }
        }
    }

    private void CloseTabButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { Tag: BrowserTabItem tab })
        {
            CloseTab(tab);
        }
    }

    private void NewTabButton_Click(object sender, RoutedEventArgs e) =>
        _ = CreateAndSelectTabAsync("velo://newtab", _windowIncognitoDefault);

    private void NewIncognitoTabButton_Click(object sender, RoutedEventArgs e) =>
        _ = CreateAndSelectTabAsync("velo://newtab", isIncognito: true);

    private void NewIncognitoWindowButton_Click(object sender, RoutedEventArgs e) =>
        LaunchNewIncognitoWindow();

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void MaxRestoreButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseWindowButton_Click(object sender, RoutedEventArgs e) => Close();

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab?.WebView?.CoreWebView2 is { CanGoBack: true } core)
        {
            core.GoBack();
        }
    }

    private void ForwardButton_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab?.WebView?.CoreWebView2 is { CanGoForward: true } core)
        {
            core.GoForward();
        }
    }

    private void ReloadStopButton_Click(object sender, RoutedEventArgs e) => ReloadOrStopActiveTab();

    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab is not null)
        {
            NavigateTabToUrl(_activeTab, "velo://newtab");
        }
    }

    private void AddressTextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        AddressTextBox.SelectAll();

    private void AddressTextBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!AddressTextBox.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            AddressTextBox.Focus();
        }
    }

    private void AddressTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _activeTab is null) return;
        e.Handled = true;

        var target = SearchEngineService.ResolveInputToUrl(AddressTextBox.Text, _settings);
        NavigateTabToUrl(_activeTab, target);
        _activeTab.WebView?.Focus();
    }

    private void SearchEngineButton_Click(object sender, RoutedEventArgs e) =>
        SearchEnginePopup.IsOpen = !SearchEnginePopup.IsOpen;

    private void SelectSearchEngineOption_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SearchEnginePreset preset })
        {
            _settings.SelectedSearchEngineId = preset.Id;
            SettingsStore.Save(_settings);
            UpdateSearchEngineBadge();

            _suppressSettingsEvents = true;
            SearchEngineSettingsCombo.SelectedValue = preset.Id;
            _suppressSettingsEvents = false;

            SearchEnginePopup.IsOpen = false;
            if (_activeTab is not null && IsNewTabUrl(_activeTab.Url))
            {
                NavigateTabToUrl(_activeTab, NewTabAlias);
            }
        }
    }

    private void AdBlockButton_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab is null) return;

        _suppressSettingsEvents = true;
        try
        {
            ShieldPopupGlobalToggle.IsChecked = _settings.AdBlockEnabled;

            if (Uri.TryCreate(_activeTab.Url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                ShieldPopupSiteAllowlistToggle.IsEnabled = true;
                ShieldPopupSiteAllowlistToggle.Content = $"Allow ads on {uri.Host}";
                ShieldPopupSiteAllowlistToggle.IsChecked = _adBlockEngine.IsSiteAllowlisted(uri.Host);
            }
            else
            {
                ShieldPopupSiteAllowlistToggle.IsEnabled = false;
                ShieldPopupSiteAllowlistToggle.Content = "Allow ads on this site";
                ShieldPopupSiteAllowlistToggle.IsChecked = false;
            }

            ShieldPopupSummaryText.Text = $"Blocked on this tab: {_activeTab.BlockedCount}";
        }
        finally
        {
            _suppressSettingsEvents = false;
        }

        AdBlockPopup.IsOpen = !AdBlockPopup.IsOpen;
    }

    private void ShieldPopupGlobalToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressSettingsEvents) return;
        _settings.AdBlockEnabled = ShieldPopupGlobalToggle.IsChecked == true;

        _suppressSettingsEvents = true;
        AdBlockEnabledCheckBox.IsChecked = _settings.AdBlockEnabled;
        _suppressSettingsEvents = false;

        SettingsStore.Save(_settings);
        RefreshAllTabsStealthScriptsAsync();
        if (_activeTab is not null)
        {
            UpdateAdBlockBadge(_activeTab);
        }
    }

    private void ShieldPopupSiteAllowlist_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressSettingsEvents || _activeTab is null) return;
        if (!Uri.TryCreate(_activeTab.Url, UriKind.Absolute, out var uri)) return;

        var allow = ShieldPopupSiteAllowlistToggle.IsChecked == true;
        _adBlockEngine.SetSiteAllowlisted(uri.Host, allow);
        _settings.AdBlockAllowlist = [.. _adBlockEngine.GetAllowlistSnapshot()];
        SettingsStore.Save(_settings);
        RefreshSettingsDynamicLists();
        RefreshAllTabsStealthScriptsAsync();
        UpdateAdBlockBadge(_activeTab);
    }

    private void ShieldPopupReload_Click(object sender, RoutedEventArgs e)
    {
        AdBlockPopup.IsOpen = false;
        ReloadOrStopActiveTab();
    }

    private void DnsEcoButton_Click(object sender, RoutedEventArgs e)
    {
        if (StudioSettingsOverlay.Visibility == Visibility.Visible && NavDnsBtn.IsChecked == true)
        {
            CloseSettingsView();
        }
        else
        {
            OpenSettingsView(NavDnsBtn);
        }
    }

    private void DownloadsButton_Click(object sender, RoutedEventArgs e) => ToggleSidePanel(DownloadsPanel);

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (StudioSettingsOverlay.Visibility == Visibility.Visible)
        {
            CloseSettingsView();
        }
        else
        {
            OpenSettingsView();
        }
    }

    private void CloseSidePanel_Click(object sender, RoutedEventArgs e)
    {
        SidePanelColumn.Width = new GridLength(0);
        DownloadsPanel.Visibility = Visibility.Collapsed;
    }

    // --- DOWNLOAD PANEL ACTIONS ---

    private void PauseDownload_Click(object sender, RoutedEventArgs e) =>
        (sender as Button)?.Tag?.As<DownloadItemModel>()?.Pause();

    private void ResumeDownload_Click(object sender, RoutedEventArgs e) =>
        (sender as Button)?.Tag?.As<DownloadItemModel>()?.Resume();

    private void CancelDownload_Click(object sender, RoutedEventArgs e) =>
        (sender as Button)?.Tag?.As<DownloadItemModel>()?.Cancel();

    private void OpenDownloadFile_Click(object sender, RoutedEventArgs e) =>
        (sender as Button)?.Tag?.As<DownloadItemModel>()?.OpenFile();

    private void OpenDownloadFolder_Click(object sender, RoutedEventArgs e) =>
        (sender as Button)?.Tag?.As<DownloadItemModel>()?.OpenFolder();

    private void ClearCompletedDownloads_Click(object sender, RoutedEventArgs e)
    {
        for (var i = _downloads.Count - 1; i >= 0; i--)
        {
            if (!_downloads[i].IsInProgress && !_downloads[i].IsPaused)
            {
                _downloads.RemoveAt(i);
            }
        }

        UpdateDownloadsIndicators();
    }

    // --- SETTINGS PANEL ACTIONS ---

    private void SettingsInstantChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressSettingsEvents) return;

        _settings.EnableStartupAnimation = StartupAnimationCheckBox.IsChecked == true;
        _settings.StartIncognitoByDefault = StartIncognitoDefaultCheckBox.IsChecked == true;
        _settings.EcoModeEnabled = EcoModeCheckBox.IsChecked == true;
        _settings.DeepUnloadEnabled = DeepUnloadCheckBox.IsChecked == true;
        _settings.AdBlockEnabled = AdBlockEnabledCheckBox.IsChecked == true;
        _settings.BlockInPagePushAndPopups = BlockIppPopupsCheckBox.IsChecked == true;
        _settings.CosmeticAdBlockEnabled = CosmeticAdBlockCheckBox.IsChecked == true;
        _settings.AutoUpdateFilterLists = AutoUpdateFiltersCheckBox.IsChecked == true;
        _settings.PromptDownloadLocation = PromptDownloadCheckBox.IsChecked == true;
        _settings.RestoreSessionTabs = RestoreTabsCheckBox.IsChecked == true;

        SettingsStore.Save(_settings);
        RefreshAllTabsStealthScriptsAsync();
        if (_activeTab is not null)
        {
            UpdateAdBlockBadge(_activeTab);
        }
    }

    private void SleepTimeoutCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSettingsEvents) return;
        if (SleepTimeoutCombo.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Tag?.ToString(), out var seconds))
        {
            _settings.TabSleepTimeoutSeconds = seconds;
            SettingsStore.Save(_settings);
        }
    }

    private async void SleepNowButton_Click(object sender, RoutedEventArgs e)
    {
        await Dispatcher.Yield();
        foreach (var tab in _tabs.ToList())
        {
            if (tab != _activeTab &&
                tab.IsInitialized &&
                !tab.IsAudioPlaying &&
                tab.WebView is { Visibility: Visibility.Collapsed, CoreWebView2: { IsSuspended: false } core })
            {
                await SuspendTabSafeAsync(tab, core);
            }
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        UpdateDnsEcoBanner(ResourceMonitorService.CaptureSnapshot(_sharedEnvironment));
    }

    private void UnloadBackgroundTabsButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var tab in _tabs.ToList())
        {
            if (tab != _activeTab &&
                !tab.IsIncognito &&
                tab.IsInitialized &&
                !tab.IsAudioPlaying)
            {
                DisposeTabWebView(tab);
                tab.IsSuspended = true;
            }
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        UpdateDnsEcoBanner(ResourceMonitorService.CaptureSnapshot(_sharedEnvironment));
    }

    private void DnsConfigUi_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSettingsEvents) return;

        _suppressSettingsEvents = true;
        try
        {
            if (sender == DnsProviderCombo && DnsProviderCombo.SelectedValue is string pid)
            {
                CustomDnsTextBox.IsEnabled = string.Equals(pid, "custom", StringComparison.OrdinalIgnoreCase);

                if (string.Equals(pid, "system", StringComparison.OrdinalIgnoreCase))
                {
                    SelectDnsModeCombo("System");
                }
                else if (DnsModeCombo.SelectedItem is ComboBoxItem currentMode &&
                         currentMode.Tag?.ToString() == "System")
                {
                    SelectDnsModeCombo("SecureDoH");
                }
            }
            else if (sender == DnsModeCombo && DnsModeCombo.SelectedItem is ComboBoxItem modeItem)
            {
                var tag = modeItem.Tag?.ToString();
                if (tag == "System")
                {
                    DnsProviderCombo.SelectedValue = "system";
                    CustomDnsTextBox.IsEnabled = false;
                }
                else if (DnsProviderCombo.SelectedValue as string == "system")
                {
                    DnsProviderCombo.SelectedValue = "cloudflare";
                    CustomDnsTextBox.IsEnabled = false;
                }
            }
        }
        finally
        {
            _suppressSettingsEvents = false;
        }
    }

    private void SelectDnsModeCombo(string tag)
    {
        foreach (ComboBoxItem item in DnsModeCombo.Items)
        {
            if (item.Tag?.ToString() == tag)
            {
                DnsModeCombo.SelectedItem = item;
                break;
            }
        }
    }

    private async void TestDnsButton_Click(object sender, RoutedEventArgs e)
    {
        var candidate = ReadPendingDnsSettingsFromUi();
        DnsProbeStatusText.Text = "Probing DNS endpoint...";

        if (candidate.DnsMode == DnsMode.System ||
            string.Equals(candidate.DnsProviderId, "system", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var sw = Stopwatch.StartNew();
                var addrs = await Dns.GetHostAddressesAsync("example.com");
                sw.Stop();
                DnsProbeStatusText.Text = $"System DNS resolved example.com in {sw.ElapsedMilliseconds} ms ({string.Join(", ", addrs.Take(2).Select(a => a.ToString()))})";
            }
            catch (Exception ex)
            {
                DnsProbeStatusText.Text = $"System DNS probe failed: {ex.Message}";
            }
            return;
        }

        // Allow testing arbitrary raw IPv4/IPv6 over UDP 53 directly too
        if (string.Equals(candidate.DnsProviderId, "custom", StringComparison.OrdinalIgnoreCase) &&
            IPAddress.TryParse(candidate.CustomDnsInput.Trim(), out var rawIp) &&
            !DnsConfigService.TryNormalizeCustomDnsToDoh(candidate.CustomDnsInput, out _, out _))
        {
            var udpResult = await DnsProbeService.ProbeUdpAsync(rawIp);
            DnsProbeStatusText.Text = udpResult.Success
                ? $"{udpResult.Message} -> {string.Join(", ", udpResult.ResolvedAddresses)} (Note: Chromium requires an https:// DoH URL for in-browser override)"
                : $"UDP probe failed: {udpResult.Message}";
            return;
        }

        if (!DnsConfigService.TryResolveDohTemplate(candidate, out var dohTemplate, out var error))
        {
            DnsProbeStatusText.Text = error ?? "Invalid DNS configuration.";
            return;
        }

        var result = await DnsProbeService.ProbeDohAsync(dohTemplate);
        DnsProbeStatusText.Text = result.Success
            ? $"{result.Message} ({result.EndpointLabel}) -> {string.Join(", ", result.ResolvedAddresses)}"
            : $"Probe failed: {result.Message}";
    }

    private void ApplyDnsButton_Click(object sender, RoutedEventArgs e)
    {
        var candidate = ReadPendingDnsSettingsFromUi();
        if (candidate.DnsMode != DnsMode.System &&
            !string.Equals(candidate.DnsProviderId, "system", StringComparison.OrdinalIgnoreCase) &&
            !DnsConfigService.TryResolveDohTemplate(candidate, out _, out var err))
        {
            DnsProbeStatusText.Text = err ?? "Invalid DoH endpoint.";
            return;
        }

        _settings.DnsMode = candidate.DnsMode;
        _settings.DnsProviderId = candidate.DnsProviderId;
        _settings.CustomDnsInput = candidate.CustomDnsInput;
        SettingsStore.Save(_settings);

        if (!_windowIncognitoDefault)
        {
            var activeIdx = _activeTab is not null ? _tabs.IndexOf(_activeTab) : 0;
            SessionStore.SaveNormalTabs(_tabs, activeIdx);
        }

        // Relaunch cleanly so WebView2 initializes a new CoreWebView2Environment with the updated Chromium DoH switches
        var exePath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exePath))
        {
            var args = _windowIncognitoDefault
                ? $"--incognito --wait-pid={Environment.ProcessId}"
                : $"--wait-pid={Environment.ProcessId}";
            Process.Start(new ProcessStartInfo(exePath, args)
            {
                UseShellExecute = true
            });
            Close();
        }
    }

    private BrowserSettings ReadPendingDnsSettingsFromUi()
    {
        var copy = _settings.Clone();
        if (DnsModeCombo.SelectedItem is ComboBoxItem modeItem &&
            Enum.TryParse<DnsMode>(modeItem.Tag?.ToString(), out var mode))
        {
            copy.DnsMode = mode;
        }

        if (DnsProviderCombo.SelectedValue is string providerId)
        {
            copy.DnsProviderId = providerId;
        }

        copy.CustomDnsInput = CustomDnsTextBox.Text.Trim();
        return copy;
    }

    private void SearchEngineSettingsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSettingsEvents) return;
        if (SearchEngineSettingsCombo.SelectedValue is string id)
        {
            _settings.SelectedSearchEngineId = id;
            SettingsStore.Save(_settings);
            UpdateSearchEngineBadge();
        }
    }

    private void AddCustomEngineButton_Click(object sender, RoutedEventArgs e)
    {
        var name = CustomEngineNameBox.Text.Trim();
        var url = CustomEngineUrlBox.Text.Trim();

        if (!SearchEngineService.TryValidateCustomEngineTemplate(name, url, out var error))
        {
            CustomEngineHintText.Text = error;
            return;
        }

        var id = "custom-" + Guid.NewGuid().ToString("N")[..6];
        var badge = name.Length <= 5 ? name : name[..4];
        var preset = new SearchEnginePreset(id, name, url, "@" + badge.ToLowerInvariant(), badge);
        _settings.CustomSearchEngines.Add(preset);
        _settings.SelectedSearchEngineId = id;
        SettingsStore.Save(_settings);

        _suppressSettingsEvents = true;
        RefreshSearchEngineCollections();
        RefreshSettingsDynamicLists();
        _suppressSettingsEvents = false;
        UpdateSearchEngineBadge();

        CustomEngineNameBox.Clear();
        CustomEngineUrlBox.Clear();
        CustomEngineHintText.Text = $"Added '{name}' and set as default.";
    }

    private void RemoveCustomEngine_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SearchEnginePreset preset }) return;
        _settings.CustomSearchEngines.RemoveAll(c => string.Equals(c.Id, preset.Id, StringComparison.OrdinalIgnoreCase));
        if (string.Equals(_settings.SelectedSearchEngineId, preset.Id, StringComparison.OrdinalIgnoreCase))
        {
            _settings.SelectedSearchEngineId = "duckduckgo";
        }
        SettingsStore.Save(_settings);

        _suppressSettingsEvents = true;
        RefreshSearchEngineCollections();
        RefreshSettingsDynamicLists();
        _suppressSettingsEvents = false;
        UpdateSearchEngineBadge();
        CustomEngineHintText.Text = $"Removed custom engine '{preset.Name}'.";
    }

    private void RemoveFavoriteFromSettings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: FavoriteLink fav }) return;
        if (FavoritesService.RemoveFavorite(_settings, fav.Id))
        {
            SettingsStore.Save(_settings);
            RefreshSettingsDynamicLists();
            SyncFavoritesToAllHomeTabs();
        }
    }

    private void ResetFavoritesSettings_Click(object sender, RoutedEventArgs e)
    {
        FavoritesService.ResetDefaults(_settings);
        SettingsStore.Save(_settings);
        RefreshSettingsDynamicLists();
        SyncFavoritesToAllHomeTabs();
    }

    private void RemoveAllowlistSite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string host }) return;
        _adBlockEngine.SetSiteAllowlisted(host, false);
        _settings.AdBlockAllowlist = [.. _adBlockEngine.GetAllowlistSnapshot()];
        SettingsStore.Save(_settings);
        RefreshSettingsDynamicLists();
        RefreshAllTabsStealthScriptsAsync();
        if (_activeTab is not null)
        {
            UpdateAdBlockBadge(_activeTab);
        }
    }

    private async void ClearBrowsingDataButton_Click(object sender, RoutedEventArgs e)
    {
        CoreWebView2BrowsingDataKinds kinds = 0;
        if (ClearCacheCheck.IsChecked == true)
        {
            kinds |= CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage;
        }
        if (ClearCookiesCheck.IsChecked == true)
        {
            kinds |= CoreWebView2BrowsingDataKinds.Cookies | CoreWebView2BrowsingDataKinds.AllDomStorage;
        }
        if (ClearHistoryCheck.IsChecked == true)
        {
            kinds |= CoreWebView2BrowsingDataKinds.BrowsingHistory | CoreWebView2BrowsingDataKinds.DownloadHistory;
            _closedNormalTabUrls.Clear();
        }

        if (kinds == 0)
        {
            ClearDataStatusText.Text = "Select at least one category to clear.";
            return;
        }

        var profile = _tabs.FirstOrDefault(static t => t.WebView?.CoreWebView2 is not null)?.WebView?.CoreWebView2?.Profile;
        if (profile is null)
        {
            ClearDataStatusText.Text = "Open at least one tab to clear profile data.";
            return;
        }

        ClearDataStatusText.Text = "Clearing...";
        await profile.ClearBrowsingDataAsync(kinds);
        ClearDataStatusText.Text = $"Selected browsing data cleared ({DateTime.Now:T}).";
    }

    private void EditCustomRulesButton_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(SettingsStore.AppDataRoot);
        if (!File.Exists(SettingsStore.CustomBlocklistPath))
        {
            File.WriteAllText(
                SettingsStore.CustomBlocklistPath,
                "# Add one domain or Adblock rule per line, e.g.:\n# ||ads.example.com^\n# 0.0.0.0 tracker.example.org\n");
        }

        Process.Start(new ProcessStartInfo(SettingsStore.CustomBlocklistPath) { UseShellExecute = true });
    }

    private void ReloadCustomRulesButton_Click(object sender, RoutedEventArgs e)
    {
        ReloadAllFilterListsFromDisk();
    }

    private void ReloadAllFilterListsFromDisk()
    {
        var customLines = File.Exists(SettingsStore.CustomBlocklistPath)
            ? File.ReadLines(SettingsStore.CustomBlocklistPath)
            : [];
        var communityLines = File.Exists(SettingsStore.CommunityBlocklistPath)
            ? File.ReadLines(SettingsStore.CommunityBlocklistPath)
            : [];
        _adBlockEngine.ReloadCustomRules(customLines, communityLines);
        AdBlockRuleCountText.Text = $"Rules loaded: {_adBlockEngine.RuleCount:N0}";
    }

    private async void SyncCommunityFiltersButton_Click(object sender, RoutedEventArgs e)
    {
        SyncFiltersButton.IsEnabled = false;
        FilterSyncStatusText.Text = "Downloading HaGeZi + Peter Lowe + AdGuard lists...";
        try
        {
            var result = await FilterListSyncService.SyncAsync(SettingsStore.CommunityBlocklistPath);
            if (result.Success)
            {
                _settings.LastFilterUpdateUtc = DateTime.UtcNow;
                SettingsStore.Save(_settings);
                ReloadAllFilterListsFromDisk();
            }

            FilterSyncStatusText.Text = result.Message;
        }
        finally
        {
            SyncFiltersButton.IsEnabled = true;
        }
    }

    private async Task SyncCommunityFiltersInBackgroundAsync()
    {
        try
        {
            var result = await FilterListSyncService.SyncAsync(SettingsStore.CommunityBlocklistPath);
            if (result.Success && !_isClosing)
            {
                _settings.LastFilterUpdateUtc = DateTime.UtcNow;
                SettingsStore.Save(_settings);
                ReloadAllFilterListsFromDisk();
                FilterSyncStatusText.Text = result.Message;
            }
        }
        catch
        {
            // Background filter sync failure is non-critical when offline.
        }
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSettingsEvents) return;
        if (ThemeCombo.SelectedValue is string themeId)
        {
            _settings.ThemeId = themeId;
            SettingsStore.Save(_settings);
            ApplyHeaderTheme(_activeTab?.IsIncognito == true);

            if (_activeTab is not null && IsNewTabUrl(_activeTab.Url))
            {
                NavigateTabToUrl(_activeTab, NewTabAlias);
            }
        }
    }

    private void BrowseDownloadFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose Download Folder",
            InitialDirectory = _settings.DownloadDirectory
        };

        if (dialog.ShowDialog(this) == true)
        {
            _settings.DownloadDirectory = dialog.FolderName;
            DownloadFolderTextBox.Text = dialog.FolderName;
            DownloadFolderFooter.Text = $"Saving to: {dialog.FolderName}";
            SettingsStore.Save(_settings);
        }
    }

    private void OpenDownloadsRootFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = string.IsNullOrWhiteSpace(_settings.DownloadDirectory)
            ? SettingsStore.GetDefaultDownloadDirectory()
            : _settings.DownloadDirectory;
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private void OpenDownloadsFromSettings_Click(object sender, RoutedEventArgs e) =>
        OpenSidePanel(DownloadsPanel);
}

internal static class ObjectCastExtensions
{
    public static T? As<T>(this object obj) where T : class => obj as T;
}
