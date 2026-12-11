<p align="center">
  <img src="VeloBrowser/Assets/VeloBrowserLogo.png" alt="VeloBrowser Logo" width="96" />
</p>

<h1 align="center">VeloBrowser</h1>

<p align="center">
  A lightweight, low-resource native Windows web browser built with <strong>.NET 10 (WPF)</strong> and <strong>Microsoft Edge WebView2</strong> — featuring a Swiss-editorial gradient UI, two-tier idle tab sleeping, stealth anti-adblock &amp; In-Page Push blocking, multi-search-engine switching, custom DNS-over-HTTPS (DoH), downloads management, and Incognito isolation.
</p>

---

## Download (Windows 10 / 11 x64)

Grab a pre-built Windows installer from **[GitHub Releases](https://github.com/mrinmoyp0/VeloBrowser/releases/latest)**:

| Installer | Size | Runtime Requirement | Best For |
|---|---:|---|---|
| **`VeloBrowserSetup.exe`** | ~60 MB | WebView2 Runtime (built into Win11 / Edge) | **Any Windows 10/11 PC** — bundles .NET 10 runtime |
| **`VeloBrowserSetup-Lite.exe`** | ~1 MB | .NET 10 Desktop Runtime + WebView2 Runtime | PCs that already have .NET 10 (`2.49 MB` on disk) |

Both installers install per-user to `%LocalAppData%\Programs\VeloBrowser` (no admin UAC prompt required), add Desktop & Start Menu shortcuts (Normal, Incognito, Uninstall), and register cleanly in Windows **Installed Apps**.

---

## Key Features

- **Tabs & Keyboard Navigation**: Multi-tab pill bar with favicons, middle-click close, audio/mute toggle, sleeping-tab indicator (`☾`), reopen closed tab (`Ctrl+Shift+T`), and lazy initialization for restored background tabs.
- **Studio Gradient UI & Liquid Glass Home Page**: Hardware-accelerated frameless `WindowChrome` (`AllowsTransparency="False"`) with a Win32 `WM_GETMINMAXINFO` hook so maximizing never covers the Windows taskbar. Includes 4 selectable editorial gradient themes (**Studio Bone**, **Studio Vermilion Sunset**, **Studio Emerald Paper**, **Editorial Noir**) plus automatic dark **Incognito Noir**, smooth startup & wordmark fade-in animations, a working omnibox + Home `[ GO → ]` search bar, and customizable **Liquid Glass Favorite Tiles** (add, edit title/URL/tag/color swatch, remove, or reset defaults).
- **Full-Canvas Studio Settings**: Uncluttered 6-category Studio Settings view (`01 Appearance & Home`, `02 Search & Links`, `03 Shield & AdBlock`, `04 DNS & Privacy`, `05 Eco & Memory`, `06 Downloads`) matching the main editorial gradient aesthetic, with controls for animations, default Incognito startup, custom search engine management, favorites management, per-site Shield allowlist removal, selective browsing data cleanup (`Cache` / `Cookies` / `History`), and independent Tier-2 Deep-Unload & IPP/popup guard toggles.
- **Low-Resource Eco Engine**:
  - Shares **one** `CoreWebView2Environment` across normal and incognito tabs (avoiding duplicate browser/GPU/network process trees).
  - Restored background tabs stay uninitialized (`0` renderer processes) until selected.
  - **Tier 1 Eco Sleep**: Suspends inactive background tabs via `TrySuspendAsync()` after configurable timeout (`15s`–`180s`, excluding tabs playing audio or downloading).
  - **Tier 2 Deep-Unload**: Disposes long-idle non-incognito WebView2 instances so their Chromium renderer exits completely, reloading cleanly when clicked.
  - Live memory telemetry (`ResourceMonitorService` via `CoreWebView2Environment.GetProcessInfos()`) displayed in the toolbar and Settings.
- **Stealth Ad, Popup, In-Page Push & Redirect Shield**:
  - Zero-allocation domain-suffix matching (`FrozenSet<string>.GetAlternateLookup<ReadOnlySpan<char>>()`).
  - Returns **`200 OK` inert surrogates** (shimmed `adsbygoogle`, `googletag`, `gtag`/`ga`, `fbevents`, `BlockAdBlock`/`FuckAdBlock`, `1×1` transparent GIF, `{}` JSON, empty HTML/CSS) instead of `403` errors so anti-adblock `onerror`/`fetch` checks do not detect blocking.
  - **Document-start script** (`AddScriptToExecuteOnDocumentCreatedAsync`) spoofs bait globals (`canRunAds = true`, `isAdBlockActive = false`), hides concrete ad containers offscreen with `1×1` `opacity: 0` (preserving `offsetHeight > 0` and `display != 'none'`), neutralizes anti-adblock modals, wraps `window.open` against popups/popunders, blocks invisible click-jacking overlays and fake links, and denies `Notification.requestPermission` / push service workers.
  - **Shadow DOM Piercing & In-Page Push (IPP) Blocking**: Wraps `Element.prototype.attachShadow` (`open` and `closed`) to detect and suppress floating corner IPP widgets (e.g., fake `"Messages"` / `Reply` / `Like` / `View` scam cards).
  - **Community Blocklist Sync**: Weekly / 1-click sync of **Peter Lowe**, **HaGeZi Multi Light**, and **AdGuard DNS Filter** cached in `%LocalAppData%\VeloBrowser\community-blocklist.txt`, plus custom user rules (`custom-blocklist.txt`) and per-site allowlisting.
- **Multiple Search Engines**: Built-in **DuckDuckGo**, **Google**, **Brave Search**, **Startpage**, **Bing**, **Qwant**, `@g` / `@ddg` / `@br` / `@sp` / `@b` / `@qw` omnibox bangs, 1-click omnibox switcher, and custom `{query}` / `%s` engines.
- **Custom DNS (DNS-over-HTTPS)**: System Default, Cloudflare (`1.1.1.1`), Cloudflare Security (`1.1.1.2`), Quad9 (`9.9.9.9`), AdGuard DNS (`94.140.14.14`), Google (`8.8.8.8`), or custom `https://` DoH URL / known IP mapping, with a live latency probe (`DnsProbeService`) and clean `--wait-pid` relaunch preserving normal tabs.
- **Downloads Drawer**: Docked side drawer (`Ctrl+J`) intercepting `DownloadStarting` with `Pause`, `Resume`, `Cancel`, `Open`, `Folder`, customizable download path, and optional save-as prompt.
- **Incognito Mode**: Both **Incognito Tabs** (`Ctrl+Shift+I`, `IsInPrivateModeEnabled = true` on `CoreWebView2ControllerOptions`) and standalone **Incognito Windows** (`Ctrl+Shift+N`, `--incognito`). Incognito tabs are never persisted to `session.json`.

---

## How It Works (Architecture)

```
VeloBrowser.slnx
├── VeloBrowser/                 # Main .NET 10 WPF browser shell (net10.0-windows)
│   ├── Assets/                  # Multi-resolution VeloBrowser.ico & VeloBrowserLogo.png
│   ├── Models/
│   │   ├── BrowserSettings.cs   # Serializable user settings & theme/engine/DNS presets
│   │   ├── BrowserTabItem.cs    # Tab view-model (lazy WebView2 ref, sleep/audio/incognito state)
│   │   └── DownloadItemModel.cs # CoreWebView2DownloadOperation wrapper (pause/resume/progress)
│   ├── Services/
│   │   ├── AdBlockEngine.cs     # FrozenSet matcher, 200 OK surrogates, Shadow DOM & IPP stealth script
│   │   ├── FilterListSyncService.cs # Downloads & deduplicates Peter Lowe / HaGeZi / AdGuard lists
│   │   ├── DnsConfigService.cs  # Chromium DoH & low-resource CLI switch builder
│   │   ├── DnsProbeService.cs   # RFC 8484 DoH & UDP port 53 latency/IP verifier
│   │   ├── FavoritesService.cs  # Liquid Glass swatch presets & Home Page favorites CRUD
│   │   ├── SearchEngineService.cs # URL vs query classifier, keyword bangs, custom templates
│   │   ├── ResourceMonitorService.cs # Shell + WebView2 per-process working set/private RAM snapshot
│   │   ├── ThemeService.cs      # DynamicResource gradient brush generator
│   │   ├── StartPageGenerator.cs # Kinetic Liquid Glass Start Page (served on https://velo.newtab/)
│   │   ├── SettingsStore.cs     # Atomic JSON persistence (%LocalAppData%\VeloBrowser\settings.json)
│   │   └── SessionStore.cs      # Normal-only tab persistence (%LocalAppData%\VeloBrowser\session.json)
│   ├── App.xaml / App.xaml.cs   # Startup (--incognito, --wait-pid, --smoke-test) & Studio styles
│   └── MainWindow.xaml(.cs)     # WindowChrome shell, Studio Settings view, Downloads drawer, WebView2 host
├── VeloBrowser.Installer/       # Native Windows setup/uninstaller (net48 WPF + Zip payload)
│   ├── SetupEngine.cs           # Zip extraction, shortcuts, HKCU Uninstall registration, cleanup
│   └── MainWindow.xaml(.cs)     # Preflight checks (WebView2 & .NET 10) + Install/Uninstall UI
├── VeloBrowser.Tests/           # xUnit automated test suite (36 tests)
└── build-installer.ps1          # Publishes VeloBrowser & packages both Windows setup EXEs
```

### Technical Notes & Known Scope

- **WPF `HwndHost` Airspace**: `WebView2` wraps a Win32 HWND, so dropdowns (`SearchEnginePopup`, `AdBlockPopup`) use WPF `<Popup>` (separate top-level HWND), Downloads uses a docked side `Grid` drawer, and the full-canvas `StudioSettingsOverlay` temporarily collapses `WebViewHostGrid` (`Visibility.Collapsed`) while open — avoiding airspace clipping without switching to slower composition hosting.
- **Custom DNS Enforcement**: WebView2 enforces encrypted **DNS-over-HTTPS (DoH)** templates via `--dns-over-https-mode` and `--dns-over-https-templates`. Arbitrary plain-UDP DNS IPs without a known DoH mapping can be probed in Settings (`Test DNS`), while browser traffic overrides require an `https://` DoH endpoint. Applying new DNS settings cleanly restarts the browser host (`--wait-pid`) because Chromium locks `UserDataFolder` options per browser process lifetime.
- **Ad-Blocker Limits**: Network/stealth surrogates and Shadow DOM heuristics block standard ad networks, popups, fake redirects, and In-Page Push widgets, though custom server-side/first-party obfuscated ads (such as dynamic SSAI video mid-rolls) may still require site-specific rules in `%LocalAppData%\VeloBrowser\custom-blocklist.txt`.

---

## How to Compile from Source

### Prerequisites

- **Windows 10 / 11 (x64)**
- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** (includes Windows Desktop targeting pack; `.NET Framework 4.8` targeting pack / Visual Studio Build Tools is used if compiling `VeloBrowser.Installer`)
- **Microsoft Edge WebView2 Runtime** (preinstalled on Windows 11 and modern Windows 10)
- **PowerShell 7 (`pwsh`)** (for `build-installer.ps1`)

### 1. Clone, Build & Run Tests

```powershell
git clone https://github.com/mrinmoyp0/VeloBrowser.git
cd VeloBrowser

dotnet restore VeloBrowser.slnx
dotnet build VeloBrowser.slnx -c Release
dotnet test VeloBrowser.slnx -c Release --no-build
```

### 2. Run the Browser Directly from Source

```powershell
dotnet run --project VeloBrowser\VeloBrowser.csproj -c Release
```

Launch directly into Incognito mode:

```powershell
dotnet run --project VeloBrowser\VeloBrowser.csproj -c Release -- --incognito
```

### 3. Compile Windows Installer `.exe` Files

```powershell
pwsh -ExecutionPolicy Bypass -File .\build-installer.ps1
```

This publishes `VeloBrowser` (`win-x64`), strips debug `.pdb` symbols, compresses the payload into `VeloBrowser.Installer\Payload\VeloBrowserPayload.zip`, builds `VeloBrowser.Installer` (`net48`), and outputs:

- `installer\VeloBrowserSetup.exe` (self-contained `win-x64`)
- `installer\VeloBrowserSetup-Lite.exe` (framework-dependent `win-x64`)

Optional build flags:

```powershell
# Build only the standalone installer or only the lite installer
pwsh -ExecutionPolicy Bypass -File .\build-installer.ps1 -SkipLite
pwsh -ExecutionPolicy Bypass -File .\build-installer.ps1 -SkipStandalone
```

Silent installer / uninstaller CLI options:

```powershell
.\installer\VeloBrowserSetup.exe /S /DIR="C:\Custom\VeloBrowser" /NO-LAUNCH
"%LocalAppData%\Programs\VeloBrowser\UninstallVeloBrowser.exe" --uninstall /S --purge
```

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+T` | Open new tab |
| `Ctrl+Shift+I` | Open new Incognito tab |
| `Ctrl+Shift+N` | Open new Incognito window |
| `Ctrl+Shift+T` | Reopen last closed normal tab |
| `Ctrl+W` | Close active tab |
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | Switch next / previous tab |
| `Ctrl+L` or `Alt+D` | Focus & select address bar |
| `F5` or `Ctrl+R` | Reload / stop current tab |
| `Alt+Left` / `Alt+Right` | Navigate back / forward |
| `Ctrl+J` | Toggle Downloads drawer |
| `Esc` | Close Studio Settings view |
