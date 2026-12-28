<p align="center">
  <img src="VeloBrowser/Assets/VeloBrowserLogo.png" alt="VeloBrowser Logo" width="96" />
</p>

# VeloBrowser

A lightweight Windows web browser built with .NET 10 (WPF) and Microsoft Edge WebView2. It supports multi-tab browsing, idle tab sleep, ad and popup blocking, custom DNS-over-HTTPS (DoH), search engine switching, a downloads panel, and Incognito mode.

## Download (Windows 10 / 11 x64)

Installers are available on [GitHub Releases](https://github.com/mrinmoyp0/VeloBrowser/releases/latest):

| Installer | Size | Requirements | Notes |
|---|---:|---|---|
| **`VeloBrowserSetup.exe`** | ~60 MB | WebView2 Runtime (preinstalled on Windows 11) | Standalone installer with .NET 10 bundled |
| **`VeloBrowserSetup-Lite.exe`** | ~1 MB | .NET 10 Desktop Runtime + WebView2 Runtime | Smaller download if .NET 10 is already installed |

Both installers install per-user under `%LocalAppData%\Programs\VeloBrowser` (no administrator prompt needed), add Desktop and Start Menu shortcuts (VeloBrowser, Incognito, and Uninstall), and register in Windows **Installed Apps**.

## Features

- **Tabs & navigation**: Tab bar with favicons, middle-click close, mute toggle, idle indicator (`☾`), reopen closed tab (`Ctrl+Shift+T`), and lazy loading for restored background tabs.
- **Themes & window behavior**: Frameless window chrome with taskbar-safe maximizing, optional startup animations, and 4 color themes (Studio Bone, Studio Vermilion Sunset, Studio Emerald Paper, Editorial Noir) plus dark Incognito mode.
- **Home page & favorites**: Built-in start page (`velo://newtab`) with a search bar and customizable favorite tiles (add, edit title/URL/tag/color, remove, or reset defaults).
- **Memory management**:
  - Shares one `CoreWebView2Environment` across normal and incognito tabs.
  - Restored background tabs stay uninitialized until selected.
  - **Idle tab sleep**: Suspends inactive background tabs after a configurable timeout (`15s` to `180s`), skipping tabs playing audio or downloading files.
  - **Deep-unload**: Unloads long-idle normal tabs to free renderer memory and reloads them when clicked.
  - Live process memory breakdown via `CoreWebView2Environment.GetProcessInfos()`.
- **Ad, popup & redirect blocking**:
  - Fast domain suffix matching (`FrozenSet<string>`) returning placeholder `200 OK` responses so pages don't break on anti-adblock checks.
  - Document-start script that hides ad elements, blocks `window.open` popups/popunders, removes invisible click overlays, blocks fake redirect notices, and suppresses push prompts (including Shadow DOM corner popups).
  - Optional community filter list sync (Peter Lowe, HaGeZi Multi Light, AdGuard DNS Filter), local `custom-blocklist.txt` rules, and a per-site allowlist.
- **Search engines**: Switch between DuckDuckGo, Google, Brave Search, Startpage, Bing, and Qwant, use address bar shortcuts (`@g`, `@ddg`, `@br`, `@sp`, `@b`, `@qw`), or add custom `{query}` / `%s` search URLs.
- **Custom DNS (DoH)**: Use System DNS, Cloudflare (`1.1.1.1`), Cloudflare Security (`1.1.1.2`), Quad9 (`9.9.9.9`), AdGuard DNS (`94.140.14.14`), Google (`8.8.8.8`), or any custom `https://` DoH URL, with a latency test and clean relaunch to apply settings.
- **Downloads panel**: Docked downloads drawer (`Ctrl+J`) with `Pause`, `Resume`, `Cancel`, `Open`, `Folder`, configurable download directory, and optional save-as prompts.
- **Settings**: Covers Appearance & Home, Search & Links, Shield & AdBlock, DNS & Privacy, Eco & Memory, and Downloads, plus clearing cache/cookies/history.
- **Incognito mode**: In-memory Incognito tabs (`Ctrl+Shift+I`) and windows (`Ctrl+Shift+N`, `--incognito`) that don't save history to `session.json`.

## Project Structure

```
VeloBrowser.slnx
├── VeloBrowser/                  # WPF browser app (.NET 10)
│   ├── Assets/                   # App icon & logo
│   ├── Models/                   # Settings, tab state, and download models
│   ├── Services/                 # AdBlock, DNS, favorites, search, start page, themes, storage
│   ├── App.xaml / App.xaml.cs    # App startup & shared styles
│   └── MainWindow.xaml(.cs)      # Main window, tabs, settings, downloads, WebView2 host
├── VeloBrowser.Installer/        # Windows installer and uninstaller (.NET Framework 4.8 WPF)
│   ├── SetupEngine.cs            # Zip extraction, shortcuts, uninstall entry, cleanup
│   └── MainWindow.xaml(.cs)      # Prerequisite checks and installer UI
├── VeloBrowser.Tests/            # xUnit unit tests
└── build-installer.ps1           # Builds both Windows installer EXEs
```

## Building from Source

### Prerequisites

- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (plus `.NET Framework 4.8` targeting pack if building `VeloBrowser.Installer`)
- Microsoft Edge WebView2 Runtime
- PowerShell 7 (`pwsh`) for `build-installer.ps1`

### Restore, Build & Test

```powershell
git clone https://github.com/mrinmoyp0/VeloBrowser.git
cd VeloBrowser

dotnet restore VeloBrowser.slnx
dotnet build VeloBrowser.slnx -c Release
dotnet test VeloBrowser.slnx -c Release --no-build
```

### Run from Source

```powershell
dotnet run --project VeloBrowser\VeloBrowser.csproj -c Release
```

Launch in Incognito mode:

```powershell
dotnet run --project VeloBrowser\VeloBrowser.csproj -c Release -- --incognito
```

### Build Windows Installers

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
