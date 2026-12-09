using System.Net;
using VeloBrowser.Models;

namespace VeloBrowser.Services;

public static class StartPageGenerator
{
    public static string BuildHtml(BrowserSettings settings, bool isIncognito)
    {
        var theme = ThemeService.Resolve(settings.ThemeId, isIncognito);
        var engine = SearchEngineService.ResolveSelectedEngine(settings);
        var dnsLabel = WebUtility.HtmlEncode(DnsConfigService.GetShortDisplayLabel(settings).ToUpperInvariant());
        var engineName = WebUtility.HtmlEncode(engine.Name.ToUpperInvariant());
        var adBlockBadge = settings.AdBlockEnabled ? "SHIELD: ON" : "SHIELD: OFF";
        var ecoBadge = settings.EcoModeEnabled ? $"ECO: {settings.TabSleepTimeoutSeconds}S" : "ECO: OFF";
        var heading = isIncognito ? "PRIVATE" : "VELOBROWSER";
        var topLeftLabel = isIncognito ? "[ INCOGNITO STUDIO ]" : "[ VELO STUDIO ]";
        var blurbText = isIncognito
            ? "Private incognito session active on Windows. Local history, cookies, and form cache stay in memory and vanish when closed."
            : "A lightweight native Windows browser engineered for speed and low memory. Built-in tracker blocking, custom DoH DNS, and instant tab sleep.";

        var bgGradient = theme.IsDark
            ? $"radial-gradient(circle at 85% 20%, rgba(242, 78, 30, 0.24), transparent 46%), radial-gradient(circle at 18% 82%, rgba(29, 158, 74, 0.14), transparent 48%), linear-gradient(135deg, {theme.SurfaceHex} 0%, {theme.AccentMidHex} 52%, {theme.AccentEndHex} 100%)"
            : $"radial-gradient(circle at 84% 18%, rgba(242, 78, 30, 0.20), transparent 48%), radial-gradient(circle at 14% 85%, rgba(29, 158, 74, 0.13), transparent 46%), linear-gradient(135deg, {theme.AccentStartHex} 0%, {theme.AccentMidHex} 50%, {theme.AccentEndHex} 100%)";

        var wordmarkGradient = theme.IsDark
            ? $"linear-gradient(106deg, #F4F3EE 0%, #F4F3EE 36%, {theme.HighlightHex} 72%, {theme.HighlightEndHex} 100%)"
            : $"linear-gradient(106deg, #0D0D0D 0%, #1C1917 38%, {theme.HighlightHex} 76%, {theme.HighlightEndHex} 100%)";

        var inputBg = theme.IsDark ? "rgba(255, 255, 255, 0.05)" : "rgba(255, 255, 255, 0.84)";
        var borderCol = theme.IsDark ? "rgba(244, 243, 238, 0.24)" : "#181818";
        var mutedCol = theme.MutedTextHex;
        var textCol = theme.PrimaryTextHex;
        var engineUrl = WebUtility.HtmlEncode(engine.UrlTemplate.Replace("{query}", "", StringComparison.Ordinal).Replace("%s", "", StringComparison.Ordinal));
        if (!engineUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            engineUrl = "https://duckduckgo.com";
        }
        else if (Uri.TryCreate(engineUrl, UriKind.Absolute, out var parsedEngineUri))
        {
            engineUrl = WebUtility.HtmlEncode($"{parsedEngineUri.Scheme}://{parsedEngineUri.Authority}");
        }

        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1.0" />
            <title>{{WebUtility.HtmlEncode(isIncognito ? "Incognito — VeloBrowser" : "VeloBrowser")}}</title>
            <style>
                * { box-sizing: border-box; margin: 0; padding: 0; }
                html, body { height: 100%; }
                body {
                    min-height: 100vh;
                    display: flex;
                    flex-direction: column;
                    justify-content: space-between;
                    padding: 24px clamp(20px, 4vw, 48px) 22px;
                    font-family: "Segoe UI Variable", "Segoe UI", system-ui, sans-serif;
                    color: {{textCol}};
                    background: {{bgGradient}};
                    overflow-x: hidden;
                }
                @keyframes fadeUp {
                    from { opacity: 0; transform: translateY(14px); }
                    to { opacity: 1; transform: translateY(0); }
                }
                @keyframes stripReveal {
                    from { opacity: 0; transform: translateY(18px); }
                    to { opacity: 1; transform: translateY(0); }
                }
                @media (prefers-reduced-motion: reduce) {
                    *, *::before, *::after { animation: none !important; transition: none !important; }
                }

                .top-bar {
                    display: flex;
                    align-items: center;
                    justify-content: space-between;
                    gap: 16px;
                    font-size: 11px;
                    font-weight: 600;
                    letter-spacing: 0.08em;
                    text-transform: uppercase;
                    color: {{textCol}};
                    animation: fadeUp 0.4s cubic-bezier(0.22, 1, 0.36, 1) both;
                }
                .top-brand {
                    display: flex;
                    align-items: center;
                    gap: 8px;
                }
                .top-mid {
                    color: {{mutedCol}};
                }

                .hero-wrap {
                    margin: 10px 0 8px;
                    animation: fadeUp 0.5s cubic-bezier(0.22, 1, 0.36, 1) 0.06s both;
                }
                .wordmark {
                    font-family: "Bahnschrift Condensed", "Arial Narrow", "Impact", "Segoe UI", sans-serif;
                    font-size: clamp(56px, 14.2vw, 204px);
                    font-weight: 800;
                    line-height: 0.85;
                    letter-spacing: -0.048em;
                    text-transform: uppercase;
                    white-space: nowrap;
                    background: {{wordmarkGradient}};
                    -webkit-background-clip: text;
                    background-clip: text;
                    -webkit-text-fill-color: transparent;
                    user-select: none;
                }

                .mid-row {
                    display: flex;
                    justify-content: flex-end;
                    margin: 10px 0 22px;
                    animation: fadeUp 0.55s cubic-bezier(0.22, 1, 0.36, 1) 0.12s both;
                }
                .mid-col {
                    width: min(560px, 100%);
                }
                .blurb {
                    font-size: 14px;
                    line-height: 1.48;
                    color: {{textCol}};
                    opacity: 0.88;
                    margin-bottom: 14px;
                    max-width: 460px;
                }
                .search-form {
                    display: flex;
                    align-items: stretch;
                    background: {{inputBg}};
                    border: 1.5px solid {{borderCol}};
                    border-radius: 2px;
                    transition: border-color 0.16s ease, box-shadow 0.16s ease;
                }
                .search-form:focus-within {
                    border-color: {{theme.HighlightHex}};
                    box-shadow: 0 8px 26px rgba(242, 78, 30, 0.15);
                }
                .search-form input {
                    flex: 1;
                    background: transparent;
                    border: none;
                    outline: none;
                    color: {{textCol}};
                    font-size: 14px;
                    padding: 12px 14px;
                }
                .search-form input::placeholder {
                    color: {{mutedCol}};
                }
                .search-form button {
                    border: none;
                    border-left: 1.5px solid {{borderCol}};
                    padding: 0 20px;
                    font-size: 11.5px;
                    font-weight: 700;
                    letter-spacing: 0.08em;
                    text-transform: uppercase;
                    color: #F4F3EE;
                    cursor: pointer;
                    background: linear-gradient(135deg, #111111 0%, {{theme.HighlightHex}} 100%);
                    transition: opacity 0.15s ease;
                }
                .search-form button:hover { opacity: 0.9; }

                .showcase {
                    animation: stripReveal 0.6s cubic-bezier(0.22, 1, 0.36, 1) 0.18s both;
                }
                .strip-header {
                    display: flex;
                    justify-content: space-between;
                    align-items: center;
                    font-size: 10.5px;
                    font-weight: 700;
                    letter-spacing: 0.08em;
                    text-transform: uppercase;
                    margin-bottom: 8px;
                    color: {{textCol}};
                }
                .cards-grid {
                    display: grid;
                    grid-template-columns: 2.3fr 1fr 1fr 1fr;
                    gap: 8px;
                    height: clamp(120px, 19vh, 178px);
                }
                @media (max-width: 720px) {
                    .cards-grid { grid-template-columns: 1fr 1fr; height: auto; }
                    .tile { min-height: 92px; }
                }
                .tile {
                    position: relative;
                    display: flex;
                    flex-direction: column;
                    justify-content: space-between;
                    padding: 14px 16px;
                    text-decoration: none;
                    color: #F4F3EE;
                    overflow: hidden;
                    border-radius: 1px;
                    transition: transform 0.2s cubic-bezier(0.22, 1, 0.36, 1), filter 0.2s ease;
                }
                .tile:hover {
                    transform: translateY(-3px);
                    filter: brightness(1.06);
                }
                .tile-1 {
                    background: linear-gradient(135deg, #F24E1E 0%, #EA580C 60%, #FB7185 100%);
                }
                .tile-1::after {
                    content: "";
                    position: absolute;
                    right: 14%;
                    bottom: -18%;
                    width: 130px;
                    height: 150px;
                    background: #0D0D0D;
                    border-radius: 65px 65px 8px 8px;
                    opacity: 0.9;
                    pointer-events: none;
                }
                .tile-2 {
                    background: linear-gradient(145deg, #1D9E4A 0%, #059669 60%, #0F766E 100%);
                }
                .tile-3 {
                    background: linear-gradient(145deg, #1C120E 0%, #3B241A 65%, #111111 100%);
                }
                .tile-4 {
                    background: linear-gradient(145deg, #A85828 0%, #D97706 65%, #78350F 100%);
                }
                .tile-kicker {
                    font-size: 10px;
                    font-weight: 700;
                    letter-spacing: 0.08em;
                    opacity: 0.85;
                    position: relative;
                    z-index: 1;
                }
                .tile-name {
                    font-size: 16px;
                    font-weight: 700;
                    letter-spacing: -0.01em;
                    position: relative;
                    z-index: 1;
                }

                .footer-row {
                    margin-top: 10px;
                    display: flex;
                    justify-content: flex-end;
                    font-size: 10px;
                    font-weight: 600;
                    letter-spacing: 0.07em;
                    color: {{mutedCol}};
                    text-transform: uppercase;
                }
            </style>
        </head>
        <body>
            <header class="top-bar">
                <div class="top-brand">
                    <svg width="18" height="18" viewBox="0 0 100 100" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
                        <defs>
                            <linearGradient id="smbg" x1="0" y1="0" x2="1" y2="1">
                                <stop offset="0%" stop-color="#111111"/>
                                <stop offset="60%" stop-color="#7C2D12"/>
                                <stop offset="100%" stop-color="#F24E1E"/>
                            </linearGradient>
                        </defs>
                        <rect x="4" y="4" width="92" height="92" rx="14" fill="url(#smbg)"/>
                        <polygon points="22,24 38,24 50,60 62,24 78,24 57,78 43,78" fill="#F4F3EE"/>
                        <rect x="68" y="66" width="12" height="12" fill="#F24E1E"/>
                    </svg>
                    <span>{{topLeftLabel}}</span>
                </div>
                <div class="top-mid">[ SEARCH: {{engineName}}, {{adBlockBadge}}, {{dnsLabel}} ]</div>
                <div>[ {{ecoBadge}} ]</div>
            </header>

            <main>
                <div class="hero-wrap">
                    <div class="wordmark">{{WebUtility.HtmlEncode(heading)}}</div>
                </div>

                <div class="mid-row">
                    <div class="mid-col">
                        <p class="blurb">{{WebUtility.HtmlEncode(blurbText)}}</p>
                        <form class="search-form" id="searchForm">
                            <input id="q" type="text" autofocus placeholder="Search with {{WebUtility.HtmlEncode(engine.Name)}} or type URL..." />
                            <button type="submit">[ GO → ]</button>
                        </form>
                    </div>
                </div>
            </main>

            <section class="showcase">
                <div class="strip-header">
                    <span>FEATURED DESTINATIONS ]</span>
                    <span>[ QUICK LAUNCH ]</span>
                </div>
                <div class="cards-grid">
                    <a class="tile tile-1" href="{{engineUrl}}">
                        <span class="tile-kicker">[ 01 / SEARCH ENGINE ]</span>
                        <span class="tile-name">{{engineName}}</span>
                    </a>
                    <a class="tile tile-2" href="https://github.com">
                        <span class="tile-kicker">[ 02 / CODE ]</span>
                        <span class="tile-name">GITHUB</span>
                    </a>
                    <a class="tile tile-3" href="https://en.wikipedia.org">
                        <span class="tile-kicker">[ 03 / INDEX ]</span>
                        <span class="tile-name">WIKIPEDIA</span>
                    </a>
                    <a class="tile tile-4" href="https://1.1.1.1/cdn-cgi/trace">
                        <span class="tile-kicker">[ 04 / DIAGNOSTICS ]</span>
                        <span class="tile-name">DNS TRACE</span>
                    </a>
                </div>
                <div class="footer-row">[ NATIVE WEBVIEW2 · LOW RESOURCE MODE · {{dnsLabel}} ]</div>
            </section>

            <script>
                document.getElementById('searchForm').addEventListener('submit', (e) => {
                    e.preventDefault();
                    const val = document.getElementById('q').value.trim();
                    if (!val) return;
                    if (window.chrome && window.chrome.webview) {
                        window.chrome.webview.postMessage(JSON.stringify({ type: 'navigate', input: val }));
                    }
                });
            </script>
        </body>
        </html>
        """;
    }
}
