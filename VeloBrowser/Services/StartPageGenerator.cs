using System.Net;
using System.Text.Json;
using VeloBrowser.Models;

namespace VeloBrowser.Services;

public static class StartPageGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string BuildHtml(BrowserSettings settings, bool isIncognito)
    {
        var theme = ThemeService.Resolve(settings.ThemeId, isIncognito);
        var engine = SearchEngineService.ResolveSelectedEngine(settings);
        var favorites = FavoritesService.EnsureFavoritesInitialized(settings);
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

        var inputBg = theme.IsDark ? "rgba(255, 255, 255, 0.08)" : "rgba(255, 255, 255, 0.78)";
        var borderCol = theme.IsDark ? "rgba(244, 243, 238, 0.26)" : "#181818";
        var modalBg = theme.IsDark ? "rgba(20, 17, 16, 0.84)" : "rgba(250, 249, 245, 0.82)";
        var mutedCol = theme.MutedTextHex;
        var textCol = theme.PrimaryTextHex;

        var favoritesJson = JsonSerializer.Serialize(favorites, JsonOptions);
        var swatchesJson = JsonSerializer.Serialize(FavoritesService.Swatches, JsonOptions);
        var animClass = settings.EnableStartupAnimation ? "anim-on" : "anim-off";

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
                    position: relative;
                }

                @keyframes nameFadeIn {
                    0% {
                        opacity: 0;
                        letter-spacing: 0.03em;
                        transform: translateY(18px) scale(0.97);
                    }
                    100% {
                        opacity: 1;
                        letter-spacing: -0.048em;
                        transform: translateY(0) scale(1);
                    }
                }
                @keyframes fadeUp {
                    from { opacity: 0; transform: translateY(14px); }
                    to { opacity: 1; transform: translateY(0); }
                }
                @keyframes glassRise {
                    from { opacity: 0; transform: translateY(18px) scale(0.98); }
                    to { opacity: 1; transform: translateY(0) scale(1); }
                }
                @media (prefers-reduced-motion: reduce) {
                    *, *::before, *::after { animation: none !important; transition: none !important; }
                }

                .anim-on .top-bar {
                    animation: fadeUp 0.4s cubic-bezier(0.16, 1, 0.3, 1) 0.02s both;
                }
                .anim-on .wordmark {
                    animation: nameFadeIn 0.54s cubic-bezier(0.16, 1, 0.3, 1) 0.03s both;
                }
                .anim-on .mid-row {
                    animation: fadeUp 0.45s cubic-bezier(0.16, 1, 0.3, 1) 0.12s both;
                }
                .anim-on .showcase {
                    animation: fadeUp 0.45s cubic-bezier(0.16, 1, 0.3, 1) 0.16s both;
                }
                .anim-on .tile {
                    animation: glassRise 0.42s cubic-bezier(0.16, 1, 0.3, 1) calc(0.16s + var(--idx, 0) * 0.04s) both;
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
                    margin: 6px 0 4px;
                }
                .wordmark {
                    display: block;
                    font-family: "Bahnschrift Condensed", "Arial Narrow", "Impact", "Segoe UI", sans-serif;
                    font-size: clamp(54px, 12.8vw, 184px);
                    font-weight: 800;
                    line-height: 0.86;
                    letter-spacing: -0.048em;
                    text-transform: uppercase;
                    white-space: nowrap;
                    background: {{wordmarkGradient}};
                    -webkit-background-clip: text;
                    background-clip: text;
                    -webkit-text-fill-color: transparent;
                    color: {{textCol}};
                    user-select: none;
                }

                .mid-row {
                    display: flex;
                    justify-content: flex-end;
                    margin: 8px 0 20px;
                }
                .mid-col {
                    width: min(560px, 100%);
                }
                .blurb {
                    font-size: 13.5px;
                    line-height: 1.5;
                    color: {{textCol}};
                    opacity: 0.88;
                    margin-bottom: 14px;
                    max-width: 470px;
                }
                .search-form {
                    display: flex;
                    align-items: stretch;
                    background: {{inputBg}};
                    backdrop-filter: blur(18px) saturate(150%);
                    -webkit-backdrop-filter: blur(18px) saturate(150%);
                    border: 1.5px solid {{borderCol}};
                    border-radius: 3px;
                    transition: border-color 0.16s ease, box-shadow 0.2s ease;
                }
                .search-form:focus-within {
                    border-color: {{theme.HighlightHex}};
                    box-shadow: 0 10px 30px rgba(242, 78, 30, 0.18);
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
                    transition: opacity 0.15s ease, transform 0.15s ease;
                }
                .search-form button:hover { opacity: 0.92; }
                .search-form button:active { transform: scale(0.98); }

                .showcase {
                    position: relative;
                }
                .strip-header {
                    display: flex;
                    justify-content: space-between;
                    align-items: center;
                    gap: 12px;
                    font-size: 10.5px;
                    font-weight: 700;
                    letter-spacing: 0.08em;
                    text-transform: uppercase;
                    margin-bottom: 10px;
                    color: {{textCol}};
                }
                .strip-actions {
                    display: flex;
                    align-items: center;
                    gap: 8px;
                }
                .mini-action-btn {
                    background: {{inputBg}};
                    backdrop-filter: blur(12px);
                    border: 1px solid {{borderCol}};
                    color: {{textCol}};
                    font-size: 10px;
                    font-weight: 700;
                    letter-spacing: 0.07em;
                    text-transform: uppercase;
                    padding: 4px 10px;
                    border-radius: 3px;
                    cursor: pointer;
                    transition: background 0.15s ease, border-color 0.15s ease, transform 0.15s ease;
                }
                .mini-action-btn:hover {
                    border-color: {{theme.HighlightHex}};
                    transform: translateY(-1px);
                }

                /* Liquid glass ambient refraction backdrop */
                .glass-stage {
                    position: relative;
                    padding: 4px 0;
                }
                .ambient-orbs {
                    position: absolute;
                    inset: 12px 24px;
                    display: flex;
                    justify-content: space-between;
                    align-items: center;
                    pointer-events: none;
                    z-index: 0;
                    overflow: visible;
                }
                .orb {
                    width: 210px;
                    height: 112px;
                    border-radius: 999px;
                    filter: blur(42px);
                    opacity: 0.68;
                }

                .cards-grid {
                    position: relative;
                    z-index: 1;
                    display: grid;
                    grid-template-columns: repeat(auto-fit, minmax(210px, 1fr));
                    gap: 12px;
                }
                @media (max-width: 720px) {
                    .cards-grid { grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); }
                }

                /* Liquid Glass Tile */
                .tile {
                    position: relative;
                    display: flex;
                    flex-direction: column;
                    justify-content: space-between;
                    padding: 15px 16px;
                    min-height: 142px;
                    text-decoration: none;
                    color: #FFFFFF;
                    overflow: hidden;
                    border-radius: 16px;
                    backdrop-filter: blur(24px) saturate(175%);
                    -webkit-backdrop-filter: blur(24px) saturate(175%);
                    box-shadow:
                        inset 0 1.5px 1px rgba(255, 255, 255, 0.58),
                        inset 0 -1px 1px rgba(0, 0, 0, 0.12),
                        0 14px 32px rgba(15, 23, 42, 0.14);
                    transition: transform 0.24s cubic-bezier(0.16, 1, 0.3, 1), box-shadow 0.24s ease, filter 0.2s ease;
                }
                .tile::before {
                    content: "";
                    position: absolute;
                    inset: 0;
                    background: linear-gradient(125deg, rgba(255,255,255,0.34) 0%, rgba(255,255,255,0.08) 38%, transparent 62%);
                    pointer-events: none;
                    transition: opacity 0.25s ease;
                }
                .tile:hover {
                    transform: translateY(-4px) scale(1.012);
                    box-shadow:
                        inset 0 2px 2px rgba(255, 255, 255, 0.72),
                        inset 0 -1px 1px rgba(0, 0, 0, 0.14),
                        0 20px 38px rgba(15, 23, 42, 0.22);
                    filter: brightness(1.04);
                }
                .tile-top {
                    display: flex;
                    justify-content: space-between;
                    align-items: flex-start;
                    gap: 8px;
                    position: relative;
                    z-index: 2;
                }
                .tile-kicker {
                    font-size: 10px;
                    font-weight: 700;
                    letter-spacing: 0.08em;
                    text-shadow: 0 1px 2px rgba(0,0,0,0.22);
                    opacity: 0.94;
                }
                .tile-controls {
                    display: flex;
                    gap: 4px;
                    opacity: 0;
                    transform: translateY(-2px);
                    transition: opacity 0.16s ease, transform 0.16s ease;
                }
                .tile:hover .tile-controls,
                .tile:focus-within .tile-controls {
                    opacity: 1;
                    transform: translateY(0);
                }
                .tile-ctrl-btn {
                    background: rgba(17, 17, 17, 0.45);
                    backdrop-filter: blur(10px);
                    border: 1px solid rgba(255, 255, 255, 0.35);
                    color: #FFFFFF;
                    border-radius: 6px;
                    font-size: 10px;
                    font-weight: 700;
                    padding: 3px 6px;
                    cursor: pointer;
                    line-height: 1.1;
                }
                .tile-ctrl-btn:hover {
                    background: rgba(17, 17, 17, 0.75);
                }
                .tile-ctrl-btn.del:hover {
                    background: #DC2626;
                }
                .tile-bottom {
                    position: relative;
                    z-index: 2;
                }
                .tile-name {
                    font-size: 16.5px;
                    font-weight: 700;
                    letter-spacing: -0.01em;
                    text-shadow: 0 1px 4px rgba(0,0,0,0.22);
                    display: block;
                }
                .tile-host {
                    font-size: 10.5px;
                    opacity: 0.82;
                    margin-top: 2px;
                    display: block;
                    white-space: nowrap;
                    overflow: hidden;
                    text-overflow: ellipsis;
                }

                .empty-favs {
                    position: relative;
                    z-index: 1;
                    border: 1.5px dashed {{borderCol}};
                    border-radius: 14px;
                    padding: 28px;
                    text-align: center;
                    background: {{inputBg}};
                    backdrop-filter: blur(16px);
                    cursor: pointer;
                    font-size: 12.5px;
                    font-weight: 600;
                    color: {{textCol}};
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

                /* Liquid Glass Favorite Editor Modal */
                .modal-backdrop {
                    position: fixed;
                    inset: 0;
                    background: rgba(10, 10, 12, 0.42);
                    backdrop-filter: blur(8px);
                    display: none;
                    align-items: center;
                    justify-content: center;
                    z-index: 9999;
                }
                .modal-backdrop.open { display: flex; }
                .modal-card {
                    width: min(440px, 92vw);
                    background: {{modalBg}};
                    backdrop-filter: blur(28px) saturate(165%);
                    -webkit-backdrop-filter: blur(28px) saturate(165%);
                    border: 1px solid rgba(255, 255, 255, 0.42);
                    box-shadow: 0 24px 60px rgba(0,0,0,0.28);
                    border-radius: 14px;
                    padding: 22px;
                    color: {{textCol}};
                    animation: glassRise 0.24s cubic-bezier(0.16, 1, 0.3, 1) both;
                }
                .modal-title {
                    font-size: 13px;
                    font-weight: 700;
                    letter-spacing: 0.08em;
                    text-transform: uppercase;
                    margin-bottom: 14px;
                }
                .field-label {
                    display: block;
                    font-size: 11px;
                    font-weight: 600;
                    color: {{mutedCol}};
                    margin-bottom: 4px;
                    margin-top: 10px;
                }
                .field-input {
                    width: 100%;
                    padding: 9px 11px;
                    border: 1px solid {{borderCol}};
                    border-radius: 4px;
                    background: {{inputBg}};
                    color: {{textCol}};
                    font-size: 13px;
                    outline: none;
                }
                .field-input:focus { border-color: {{theme.HighlightHex}}; }
                .swatch-row {
                    display: flex;
                    gap: 8px;
                    margin-top: 8px;
                    flex-wrap: wrap;
                }
                .swatch-btn {
                    width: 34px;
                    height: 26px;
                    border-radius: 7px;
                    border: 2px solid transparent;
                    cursor: pointer;
                    box-shadow: inset 0 1px 1px rgba(255,255,255,0.6);
                }
                .swatch-btn.active {
                    border-color: {{textCol}};
                    transform: scale(1.08);
                }
                .modal-err {
                    color: #DC2626;
                    font-size: 11.5px;
                    margin-top: 8px;
                    min-height: 16px;
                }
                .modal-actions {
                    display: flex;
                    justify-content: flex-end;
                    gap: 8px;
                    margin-top: 16px;
                }
                .modal-save {
                    border: none;
                    padding: 8px 16px;
                    border-radius: 4px;
                    font-size: 11.5px;
                    font-weight: 700;
                    text-transform: uppercase;
                    letter-spacing: 0.06em;
                    color: #FFFFFF;
                    cursor: pointer;
                    background: linear-gradient(135deg, #111111 0%, {{theme.HighlightHex}} 100%);
                }
            </style>
        </head>
        <body class="{{animClass}}">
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
                            <button id="goBtn" type="submit">[ GO → ]</button>
                        </form>
                    </div>
                </div>
            </main>

            <section class="showcase">
                <div class="strip-header">
                    <span>FEATURED FAVORITES ]</span>
                    <div class="strip-actions">
                        <button type="button" class="mini-action-btn" id="addFavBtn">[ + ADD FAVORITE ]</button>
                        <button type="button" class="mini-action-btn" id="resetFavBtn" title="Restore default quick links">[ RESET ]</button>
                    </div>
                </div>

                <div class="glass-stage">
                    <div class="ambient-orbs" id="ambientOrbs"></div>
                    <div class="cards-grid" id="cardsGrid"></div>
                </div>

                <div class="footer-row">[ NATIVE WEBVIEW2 · LIQUID GLASS FAVORITES · {{dnsLabel}} ]</div>
            </section>

            <!-- Favorite Add/Edit Modal -->
            <div class="modal-backdrop" id="favModal">
                <div class="modal-card">
                    <div class="modal-title" id="favModalTitle">[ ADD QUICK LINK ]</div>
                    <label class="field-label" for="favTitleInput">Title</label>
                    <input class="field-input" id="favTitleInput" type="text" placeholder="e.g. YouTube" />
                    <label class="field-label" for="favUrlInput">Website URL</label>
                    <input class="field-input" id="favUrlInput" type="text" placeholder="e.g. https://youtube.com" />
                    <label class="field-label" for="favTagInput">Category Tag</label>
                    <input class="field-input" id="favTagInput" type="text" placeholder="e.g. MEDIA" maxlength="16" />
                    <label class="field-label">Liquid Glass Color</label>
                    <div class="swatch-row" id="swatchRow"></div>
                    <div class="modal-err" id="favModalError"></div>
                    <div class="modal-actions">
                        <button type="button" class="mini-action-btn" id="favCancelBtn">[ CANCEL ]</button>
                        <button type="button" class="modal-save" id="favSaveBtn">[ SAVE ]</button>
                    </div>
                </div>
            </div>

            <script>
                (() => {
                    let favorites = {{favoritesJson}};
                    const swatches = {{swatchesJson}};
                    let editingId = null;
                    let selectedColorId = swatches[0].id;

                    const postHost = (payload) => {
                        if (window.chrome && window.chrome.webview) {
                            window.chrome.webview.postMessage(JSON.stringify(payload));
                            return true;
                        }
                        return false;
                    };

                    // Search Bar Submit + Arrow Click (both bound cleanly)
                    const qInput = document.getElementById('q');
                    const goBtn = document.getElementById('goBtn');
                    const searchForm = document.getElementById('searchForm');

                    const triggerSearch = (e) => {
                        if (e) e.preventDefault();
                        const val = (qInput.value || '').trim();
                        if (!val) {
                            qInput.focus();
                            return;
                        }
                        if (!postHost({ type: 'navigate', input: val })) {
                            location.href = 'https://velo.newtab/?q=' + encodeURIComponent(val);
                        }
                    };

                    searchForm.addEventListener('submit', triggerSearch);
                    goBtn.addEventListener('click', triggerSearch);

                    const findSwatch = (id) => swatches.find(s => s.id === id) || swatches[0];

                    const renderFavorites = () => {
                        const grid = document.getElementById('cardsGrid');
                        const orbs = document.getElementById('ambientOrbs');
                        grid.innerHTML = '';
                        orbs.innerHTML = '';

                        if (!favorites || favorites.length === 0) {
                            const empty = document.createElement('button');
                            empty.type = 'button';
                            empty.className = 'empty-favs';
                            empty.textContent = '[ + ADD YOUR FIRST FAVORITE WEBSITE ]';
                            empty.addEventListener('click', () => openFavModal(null));
                            grid.appendChild(empty);
                            return;
                        }

                        favorites.forEach((fav, idx) => {
                            const sw = findSwatch(fav.glassColorId);

                            // Glowing ambient orb behind liquid glass card for refraction
                            if (idx < 4) {
                                const orb = document.createElement('div');
                                orb.className = 'orb';
                                orb.style.background = sw.orbColorHex;
                                orbs.appendChild(orb);
                            }

                            const card = document.createElement('a');
                            card.className = 'tile';
                            card.href = fav.url;
                            card.style.setProperty('--idx', String(idx));
                            card.style.background = `linear-gradient(135deg, ${sw.tintStartRgba}, ${sw.tintEndRgba})`;
                            card.style.border = `1px solid ${sw.borderRgba}`;

                            const top = document.createElement('div');
                            top.className = 'tile-top';

                            const kicker = document.createElement('span');
                            kicker.className = 'tile-kicker';
                            const num = String(idx + 1).padStart(2, '0');
                            kicker.textContent = `[ ${num} / ${(fav.tag || 'LINK').toUpperCase()} ]`;

                            const ctrls = document.createElement('div');
                            ctrls.className = 'tile-controls';

                            const editBtn = document.createElement('button');
                            editBtn.type = 'button';
                            editBtn.className = 'tile-ctrl-btn';
                            editBtn.textContent = '✎';
                            editBtn.title = 'Edit favorite';
                            editBtn.addEventListener('click', (ev) => {
                                ev.preventDefault();
                                ev.stopPropagation();
                                openFavModal(fav);
                            });

                            const delBtn = document.createElement('button');
                            delBtn.type = 'button';
                            delBtn.className = 'tile-ctrl-btn del';
                            delBtn.textContent = '✕';
                            delBtn.title = 'Remove favorite';
                            delBtn.addEventListener('click', (ev) => {
                                ev.preventDefault();
                                ev.stopPropagation();
                                postHost({ type: 'remove-favorite', id: fav.id });
                            });

                            ctrls.appendChild(editBtn);
                            ctrls.appendChild(delBtn);
                            top.appendChild(kicker);
                            top.appendChild(ctrls);

                            const bottom = document.createElement('div');
                            bottom.className = 'tile-bottom';

                            const title = document.createElement('span');
                            title.className = 'tile-name';
                            title.textContent = fav.title;

                            const hostSpan = document.createElement('span');
                            hostSpan.className = 'tile-host';
                            try { hostSpan.textContent = new URL(fav.url).hostname; } catch { hostSpan.textContent = fav.url; }

                            bottom.appendChild(title);
                            bottom.appendChild(hostSpan);

                            card.appendChild(top);
                            card.appendChild(bottom);
                            grid.appendChild(card);
                        });
                    };

                    const modal = document.getElementById('favModal');
                    const modalTitle = document.getElementById('favModalTitle');
                    const titleInput = document.getElementById('favTitleInput');
                    const urlInput = document.getElementById('favUrlInput');
                    const tagInput = document.getElementById('favTagInput');
                    const errBox = document.getElementById('favModalError');
                    const swatchRow = document.getElementById('swatchRow');

                    const renderSwatches = () => {
                        swatchRow.innerHTML = '';
                        swatches.forEach(sw => {
                            const btn = document.createElement('button');
                            btn.type = 'button';
                            btn.className = 'swatch-btn' + (sw.id === selectedColorId ? ' active' : '');
                            btn.title = sw.name;
                            btn.style.background = `linear-gradient(135deg, ${sw.tintStartRgba}, ${sw.tintEndRgba})`;
                            btn.addEventListener('click', () => {
                                selectedColorId = sw.id;
                                renderSwatches();
                            });
                            swatchRow.appendChild(btn);
                        });
                    };

                    const openFavModal = (fav) => {
                        errBox.textContent = '';
                        if (fav) {
                            editingId = fav.id;
                            modalTitle.textContent = '[ EDIT FAVORITE ]';
                            titleInput.value = fav.title || '';
                            urlInput.value = fav.url || '';
                            tagInput.value = fav.tag || '';
                            selectedColorId = fav.glassColorId || swatches[0].id;
                        } else {
                            editingId = null;
                            modalTitle.textContent = '[ ADD FAVORITE ]';
                            titleInput.value = '';
                            urlInput.value = '';
                            tagInput.value = 'LINK';
                            selectedColorId = swatches[favorites.length % swatches.length].id;
                        }
                        renderSwatches();
                        modal.classList.add('open');
                        setTimeout(() => titleInput.focus(), 40);
                    };

                    const closeFavModal = () => modal.classList.remove('open');

                    document.getElementById('addFavBtn').addEventListener('click', () => openFavModal(null));
                    document.getElementById('resetFavBtn').addEventListener('click', () => postHost({ type: 'reset-favorites' }));
                    document.getElementById('favCancelBtn').addEventListener('click', closeFavModal);
                    modal.addEventListener('click', (e) => { if (e.target === modal) closeFavModal(); });

                    document.getElementById('favSaveBtn').addEventListener('click', () => {
                        const rawUrl = (urlInput.value || '').trim();
                        if (!rawUrl) {
                            errBox.textContent = 'Please enter a website URL.';
                            return;
                        }
                        postHost({
                            type: editingId ? 'update-favorite' : 'add-favorite',
                            id: editingId,
                            title: titleInput.value,
                            url: rawUrl,
                            tag: tagInput.value,
                            glassColorId: selectedColorId
                        });
                    });

                    window.__veloSyncFavorites = (updatedList, serverError) => {
                        if (serverError) {
                            errBox.textContent = serverError;
                            return;
                        }
                        favorites = updatedList || [];
                        closeFavModal();
                        renderFavorites();
                    };

                    renderFavorites();
                })();
            </script>
        </body>
        </html>
        """;
    }
}
