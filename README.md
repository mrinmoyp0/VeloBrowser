<p align="center">
  <img src="VeloBrowser/Assets/VeloBrowserLogo.png" alt="VeloBrowser Logo" width="96" />
</p>

<h1 align="center">VeloBrowser</h1>

<p align="center">
  A lightweight native Windows web browser built with <strong>.NET 10 (WPF)</strong> and <strong>Microsoft Edge WebView2</strong>. Supports multi-tab browsing, automatic tab sleep, built-in ad and popup blocking, custom DNS-over-HTTPS (DoH), multi-engine search, download management, and Incognito mode.
</p>

---

## Download (Windows 10 / 11 x64)

Download the installer from **[GitHub Releases](https://github.com/mrinmoyp0/VeloBrowser/releases/latest)**:

| Installer | Size | Requirements | Notes |
|---|---:|---|---|
| **`VeloBrowserSetup.exe`** | ~60 MB | WebView2 Runtime (preinstalled on Windows 11) | Standalone installer with bundled .NET 10 runtime |
| **`VeloBrowserSetup-Lite.exe`** | ~1 MB | .NET 10 Desktop Runtime + WebView2 Runtime | Smaller download for systems with .NET 10 already installed |

Installers install per-user under `%LocalAppData%\Programs\VeloBrowser` (no administrator UAC required), create Desktop and Start Menu shortcuts (VeloBrowser, Incognito, and Uninstall), and register in Windows **Installed Apps**.

---

## Features

- **Tabs & Shortcuts**: Tab strip with favicons, middle-click close, mute toggle, idle indicator (`☾`), reopen closed tab (`Ctrl+Shift+T`), and lazy tab initialization on session restore.
- **Window & Gradient Themes**: Frameless `WindowChrome` (`AllowsTransparency="False"`) with taskbar-safe maximizing (`WM_GETMINMAXINFO`), optional startup and home wordmark fade-in animations, and 4 themes (**Studio Bone**, **Studio Vermilion Sunset**, **Studio Emerald Paper**, **Editorial Noir**) plus dark **Incognito Noir**.
- **Start Page & Liquid Glass Favorites**: Built-in Home Page (`velo://newtab`) with a search bar and translucent Liquid Glass favorite tiles that support adding, editing (title, URL, category tag, and color swatch), removing, and resetting to defaults.
- **Low-Resource Tab Management**:
  - Shares a single `CoreWebView2Environment` across normal and incognito tabs.
  - Restored background tabs remain uninitialized until clicked.
  - **Idle Tab Sleep**: Suspends inactive background tabs via `TrySuspendAsync()` after a configurable timeout (`15s` to `180s`), skipping tabs playing audio or active downloads.
  - **Deep-Unload**: Unloads long-idle non-incognito WebView2 instances to free renderer memory, reloading them when selected.
  - Live shell and WebView2 process memory breakdown via `CoreWebView2Environment.GetProcessInfos()`.
- **Ad, Popup & Redirect Blocking**:
  - Fast domain suffix matching (`FrozenSet<string>`) returning inert `200 OK` placeholder payloads so anti-adblock checks are less likely to break pages.
  - Document-start script handling cosmetic ad hiding, `window.open` popup/popunder blocking, invisible click-overlay protection, fake redirect notices, and notification/push prompt blocking.
  - Shadow DOM inspection (`open` and `closed` roots) for floating corner In-Page Push cards.
  - Optional community filter list sync (Peter Lowe, HaGeZi Multi Light, AdGuard DNS Filter), local custom rules (`custom-blocklist.txt`), and per-site allowlisting.
- **Multiple Search Engines**: Switch between DuckDuckGo, Google, Brave Search, Startpage, Bing, and Qwant, use omnibox bangs (`@g`, `@ddg`, `@br`, `@sp`, `@b`, `@qw`), or add custom `{query}` / `%s` search templates.
- **Custom DNS (DNS-over-HTTPS)**: Choose System DNS, Cloudflare (`1.1.1.1`), Cloudflare Security (`1.1.1.2`), Quad9 (`9.9.9.9`), AdGuard DNS (`94.140.14.14`), Google (`8.8.8.8`), or a custom `https://` DoH URL, with a built-in latency probe and clean relaunch to apply Chromium DNS flags.
- **Downloads Drawer**: Docked downloads panel (`Ctrl+J`) with `Pause`, `Resume`, `Cancel`, `Open`, `Folder`, configurable download directory, and optional save-location prompt.
- **Studio Settings**: 6-section settings view (`Appearance & Home`, `Search & Links`, `Shield & AdBlock`, `DNS & Privacy`, `Eco & Memory`, `Downloads`) including default Incognito startup, IPP/popup guard toggles, favorites and custom engine management, allowlist editor, and selective browsing data clearing.
- **Incognito Mode**: Isolated in-memory **Incognito Tabs** (`Ctrl+Shift+I`) and **Incognito Windows** (`Ctrl+Shift+N`, `--incognito`) that do not save history to `session.json`.

---

## Project Structure

```
VeloBrowser.slnx
├── VeloBrowser/                  # WPF browser application (.NET 10)
│   ├── Assets/                   # Application icon & logo PNG
│   ├── Models/                   # Settings, tab state, and download models
│   ├── Services/                 # AdBlock, DNS, favorites, search, start page, themes, storage
│   ├── App.xaml / App.xaml.cs    # App startup & shared styles
│   └── MainWindow.xaml(.cs)      # Main window, tabs, settings overlay, downloads drawer, WebView2 host
├── VeloBrowser.Installer/        # Windows setup and uninstaller (.NET Framework 4.8 WPF)
│   ├── SetupEngine.cs            # Zip extraction, shortcuts, registry uninstall entry, cleanup
│   └── MainWindow.xaml(.cs)      # Prerequisite checks and installer UI
├── VeloBrowser.Tests/            # xUnit unit tests
└── build-installer.ps1           # Builds both Windows installer EXEs
```

---

## Building from Source

### Prerequisites

- **Windows 10 / 11 (x64)**
- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)** (plus `.NET Framework 4.8` targeting pack if building `VeloBrowser.Installer`)
- **Microsoft Edge WebView2 Runtime** (preinstalled on Windows 11 and most Windows 10 systems)
- **PowerShell 7 (`pwsh`)** (for `build-installer.ps1`)

### 1. Restore, Build & Test

```powershell
git clone https://github.com/mrinmoyp0/VeloBrowser.git
cd VeloBrowser

dotnet restore VeloBrowser.slnx
dotnet build VeloBrowser.slnx -c Release
dotnet test VeloBrowser.slnx -c Release --no-build
```

### 2. Run from Source

```powershell
dotnet run --project VeloBrowser\VeloBrowser.csproj -c Release
```

Launch in Incognito mode:

```powershell
dotnet run --project VeloBrowser\VeloBrowser.csproj -c Release -- --incognito
```

### 3. Build Windows Installers

```powershell
pwsh -ExecutionPolicy Bypass -File .\build-installer.ps1
```

Outputs:
- `installer\VeloBrowserSetup.exe` (self-contained `win-x64`)
- `installer\VeloBrowserSetup-Lite.exe` (framework-dependent `win-x64`)

Optional switches:

```powershell
pwsh -ExecutionPolicy Bypass -File .\build-installer.ps1 -SkipLite
pwsh -ExecutionPolicy Bypass -File .\build-installer.ps1 -SkipStandalone
```

Silent install / uninstall flags:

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
| `Ctrl+L` or `Alt+D` | Focus address bar |
| `F5` or `Ctrl+R` | Reload / stop current tab |
| `Alt+Left` / `Alt+Right` | Back / forward |
| `Ctrl+J` | Toggle Downloads drawer |
| `Esc` | Close Settings overlay |
