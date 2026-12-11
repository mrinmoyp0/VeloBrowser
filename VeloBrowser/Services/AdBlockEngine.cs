using System.Collections.Frozen;
using System.IO;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace VeloBrowser.Services;

public sealed record SurrogatePayload(int StatusCode, string ReasonPhrase, string ContentType, byte[] Body)
{
    public string BuildHeaders() =>
        $"Content-Type: {ContentType}\r\nAccess-Control-Allow-Origin: *\r\nCache-Control: public, max-age=3600\r\n";
}

public sealed class AdBlockEngine
{
    private static readonly string[] BuiltInBlockedDomains =
    [
        // Google Ads, Trackers & Anti-Adblock Funding Choices
        "doubleclick.net",
        "googleadservices.com",
        "googlesyndication.com",
        "googletagmanager.com",
        "google-analytics.com",
        "googletagservices.com",
        "adservice.google.com",
        "pagead2.googlesyndication.com",
        "tpc.googlesyndication.com",
        "adclick.g.doubleclick.net",
        "stats.g.doubleclick.net",
        "fundingchoicesmessages.google.com",

        // Anti-Adblock Detection SDKs
        "getadmiral.com",
        "admiral.com",
        "blockadblock.com",
        "fuckadblock.com",
        "detectadblock.com",
        "adback.io",
        "antiblock.org",

        // Meta / Social Trackers
        "connect.facebook.net",
        "pixel.facebook.com",
        "an.facebook.com",
        "analytics.tiktok.com",
        "ads-api.tiktok.com",
        "tr.snapchat.com",
        "sc-static.net",
        "ads-twitter.com",
        "analytics.twitter.com",
        "px.ads.linkedin.com",
        "snap.licdn.com",
        "ct.pinterest.com",

        // Major Ad Networks & Exchanges
        "amazon-adsystem.com",
        "adnxs.com",
        "rubiconproject.com",
        "pubmatic.com",
        "openx.net",
        "criteo.com",
        "criteo.net",
        "casalemedia.com",
        "indexww.com",
        "bidswitch.net",
        "smartadserver.com",
        "taboola.com",
        "outbrain.com",
        "revcontent.com",
        "mgid.com",
        "zergnet.com",
        "sharethrough.com",
        "triplelift.com",
        "33across.com",
        "media.net",
        "adroll.com",
        "adform.net",
        "adsrvr.org",
        "rlcdn.com",
        "demdex.net",
        "krxd.net",
        "bluekai.com",
        "exelator.com",
        "moatads.com",
        "doubleverify.com",
        "adsafeprotected.com",
        "serving-sys.com",
        "zemanta.com",
        "yieldmo.com",
        "spotxchange.com",
        "teads.tv",
        "adcolony.com",
        "applovin.com",
        "chartboost.com",
        "unityads.unity3d.com",
        "vungle.com",
        "inmobi.com",
        "flurry.com",
        "branch.io",
        "appsflyer.com",
        "adjust.com",
        "kochava.com",
        "singular.net",

        // Analytics / Session Replay / Telemetry
        "scorecardresearch.com",
        "quantserve.com",
        "hotjar.com",
        "hotjar.io",
        "fullstory.com",
        "mouseflow.com",
        "crazyegg.com",
        "luckyorange.com",
        "mixpanel.com",
        "amplitude.com",
        "segment.io",
        "segment.com",
        "heapanalytics.com",
        "clarity.ms",
        "newrelic.com",
        "nr-data.net",
        "bugsnag.com",
        "omtrdc.net",
        "2o7.net",
        "chartbeat.com",
        "chartbeat.net",
        "pardot.com",
        "marketo.net",
        "hubspot.com",
        "hs-analytics.net",
        "hsadspixel.net",
        "optimizely.com",
        "kissmetrics.com",

        // Microsoft / Yahoo / Bing Ad Trackers
        "bat.bing.com",
        "ads.yahoo.com",
        "adtech.de",
        "adtechus.com",
        "advertising.com",
        "gemini.yahoo.com",

        // Ad-heavy CDN / Redirect Subdomains
        "ad.doubleclick.net",
        "pagead.l.doubleclick.net",
        "partner.googleadservices.com",
        "www.googleadservices.com",
        "securepubads.g.doubleclick.net"
    ];

    private static readonly string[] PopunderAndRedirectDomainSeeds =
    [
        "popads.net",
        "popcash.net",
        "propellerads.com",
        "propellerclick.com",
        "adsterra.com",
        "adsterratools.com",
        "exoclick.com",
        "juicyads.com",
        "trafficjunky.net",
        "clickadu.com",
        "hilltopads.net",
        "pushame.com",
        "onclickads.net",
        "yllix.com",
        "admaven.com",
        "adtelligent.com",
        "buysellads.com",
        "carbonads.com",
        "srv.carbonads.net",
        "ethicalads.io",
        "monetag.com",
        "richpush.co",
        "evadav.com",
        "galaksion.com",
        "tsyndicate.com",
        "realsrv.com",
        "trafficstars.com",
        "ero-advertising.com",
        "plugrush.com",
        "bidvertiser.com",
        "infolinks.com",
        "adskeeper.co.uk",
        "betteradsystem.com",
        "adf.ly",
        "adfly.com",
        "ouo.io",
        "ouo.press",
        "sh.st",
        "bc.vc",
        "linkvertise.com",
        "shrinkme.io",
        "exe.io",
        "za.gl",
        "clk.sh",
        "fc.lc",
        "gplinks.co",
        "adclick.g.doubleclick.net",
        "googleadservices.com",

        // In-Page Push (IPP), Rotating Burner Ad Networks & Push Spam
        "propush.me",
        "pushwelcome.com",
        "push-notifications.top",
        "notifpush.com",
        "pushprofit.net",
        "dolohen.com",
        "alwingulla.com",
        "glimtors.net",
        "effectivegatecpm.com",
        "highperformanceformat.com",
        "topcreativeformat.com",
        "profitabledisplaynetwork.com",
        "revenuecpmgate.com",
        "acscdn.com",
        "dtscout.com",
        "onclasrv.com",
        "onclickmax.com",
        "onclickperformance.com",
        "pushwhy.com",
        "pushengage.com",
        "izooto.com",
        "gravitec.net",
        "subscribers.com",
        "aimtell.com",
        "webpushs.com",
        "notifyvisitors.com",
        "notix.io",
        "inpage-push.com",
        "magsrv.com",
        "mnaspm.com",
        "tzegilo.com",
        "voocast.com",
        "zuphaims.com",
        "thaudray.com",
        "glizaucha.com",
        "grookilte.net",
        "phengung.net",
        "upskittiana.com",
        "doodlepops.com",
        "boudja.com",
        "choupsee.com",
        "oaphoace.net",
        "nephooch.com",
        "voochaud.com",
        "whengyro.com",
        "a-ads.com",
        "ad-maven.com",
        "coinzilla.com"
    ];

    private static readonly string[] BuiltInPathPatterns =
    [
        "/pagead/",
        "/ads/ga-audiences",
        "/gtag/js",
        "/adserver/",
        "/adservice/",
        "/doubleclick/",
        "/prebid",
        "/adsense/",
        "/adsystem/",
        "/pixel/track",
        "/telemetry/collect",
        "/blockadblock",
        "/fuckadblock",
        "/detectadblock",
        "/popunder",
        "/afu.php",
        "/pfe/current/",
        "ntfc.php",
        "/inpage-push",
        "/ipp.js"
    ];

    private static readonly string[] ThirdPartyIppScriptTokens =
    [
        "/invoke.js",
        "/tag.min.js",
        "/inpage",
        "/ipp.",
        "zoneid=",
        "pzoneid=",
        "ymid="
    ];

    private static readonly string[] RedirectPathPatterns =
    [
        "/afu.php",
        "/popunder",
        "/pop.js",
        "/clickunder",
        "/adclick",
        "/aclick",
        "/clickserve",
        "/go.php?",
        "/out.php?",
        "/pagead/aclk",
        "adurl=",
        "popunder="
    ];

    // Pre-allocated static 200 OK stealth surrogate payloads (zero per-request byte allocation)
    private static readonly byte[] GenericScriptStubBytes =
        Encoding.UTF8.GetBytes("/* ok */\nwindow.canRunAds=true;window.isAdBlockActive=false;window.adblockDetected=false;");

    private static readonly byte[] AdsByGoogleStubBytes =
        Encoding.UTF8.GetBytes("""
            window.canRunAds=true;window.isAdBlockActive=false;
            (function(){
              var q=window.adsbygoogle||[];
              q.loaded=true;
              q.push=function(){return 1;};
              window.adsbygoogle=q;
            })();
            """);

    private static readonly byte[] GoogleTagStubBytes =
        Encoding.UTF8.GetBytes("""
            window.canRunAds=true;window.isAdBlockActive=false;
            (function(){
              var noop=function(){return slotStub;};
              var pubadsStub={addEventListener:function(){return pubadsStub;},setTargeting:function(){return pubadsStub;},enableSingleRequest:function(){},collapseEmptyDivs:function(){},refresh:function(){},clear:function(){}};
              var slotStub={addService:function(){return slotStub;},defineSizeMapping:function(){return slotStub;},setTargeting:function(){return slotStub;}};
              var gt=window.googletag||{};
              gt.apiReady=true;
              gt.cmd=gt.cmd||[];
              var origPush=gt.cmd.push;
              gt.cmd.push=function(fn){try{if(typeof fn==='function')fn();}catch(e){}return 1;};
              gt.pubads=function(){return pubadsStub;};
              gt.defineSlot=noop;
              gt.sizeMapping=function(){return {addSize:function(){return this;},build:function(){return [];}};};
              gt.enableServices=function(){};
              gt.display=function(){};
              window.googletag=gt;
              try{for(var i=0;i<gt.cmd.length;i++){if(typeof gt.cmd[i]==='function')gt.cmd[i]();}}catch(e){}
            })();
            """);

    private static readonly byte[] AnalyticsStubBytes =
        Encoding.UTF8.GetBytes("""
            window.dataLayer=window.dataLayer||[];
            window.gtag=window.gtag||function(){};
            window.ga=window.ga||function(){};
            """);

    private static readonly byte[] FbEventsStubBytes =
        Encoding.UTF8.GetBytes("window.fbq=window.fbq||function(){};window._fbq=window.fbq;");

    private static readonly byte[] AntiAdBlockShimBytes =
        Encoding.UTF8.GetBytes("""
            window.canRunAds=true;window.isAdBlockActive=false;window.adblockDetected=false;window.noAdBlock=true;
            (function(){
              function FakeDetector(){
                this._notDetected=[];
                this.on=function(detected,fn){if(!detected&&typeof fn==='function'){this._notDetected.push(fn);try{fn();}catch(e){}}return this;};
                this.onDetected=function(){return this;};
                this.onNotDetected=function(fn){return this.on(false,fn);};
                this.check=function(){for(var i=0;i<this._notDetected.length;i++){try{this._notDetected[i]();}catch(e){}}return false;};
                this.setOption=function(){return this;};
              }
              var inst=new FakeDetector();
              window.BlockAdBlock=FakeDetector;
              window.FuckAdBlock=FakeDetector;
              window.blockAdBlock=inst;
              window.fuckAdBlock=inst;
            })();
            """);

    private static readonly byte[] TransparentGifBytes =
    [
        0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x01, 0x00, 0x01, 0x00,
        0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0x21,
        0xF9, 0x04, 0x01, 0x00, 0x00, 0x00, 0x00, 0x2C, 0x00, 0x00,
        0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x44,
        0x01, 0x00, 0x3B
    ];

    private static readonly byte[] EmptyCssBytes = Encoding.UTF8.GetBytes("/* */");
    private static readonly byte[] EmptyHtmlBytes = Encoding.UTF8.GetBytes("<!doctype html><html><body></body></html>");
    private static readonly byte[] EmptyJsonBytes = Encoding.UTF8.GetBytes("{}");

    private readonly object _sync = new();
    private FrozenSet<string> _blockedDomains;
    private FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> _domainLookup;
    private readonly FrozenSet<string> _popunderDomains;
    private readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> _popunderLookup;
    private readonly HashSet<string> _allowlist = new(StringComparer.OrdinalIgnoreCase);

    public AdBlockEngine(IEnumerable<string>? customRules = null, IEnumerable<string>? allowlist = null)
    {
        var merged = new HashSet<string>(BuiltInBlockedDomains, StringComparer.OrdinalIgnoreCase);
        merged.UnionWith(PopunderAndRedirectDomainSeeds);

        if (customRules is not null)
        {
            foreach (var line in customRules)
            {
                if (TryParseRuleDomain(line, out var domain))
                {
                    merged.Add(domain);
                }
            }
        }

        _blockedDomains = merged.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        _domainLookup = _blockedDomains.GetAlternateLookup<ReadOnlySpan<char>>();

        _popunderDomains = PopunderAndRedirectDomainSeeds.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        _popunderLookup = _popunderDomains.GetAlternateLookup<ReadOnlySpan<char>>();

        if (allowlist is not null)
        {
            foreach (var host in allowlist)
            {
                if (!string.IsNullOrWhiteSpace(host))
                {
                    _allowlist.Add(host.Trim());
                }
            }
        }
    }

    public int RuleCount => _blockedDomains.Count + BuiltInPathPatterns.Length + RedirectPathPatterns.Length;

    public bool IsSiteAllowlisted(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        lock (_sync)
        {
            return _allowlist.Contains(host.Trim());
        }
    }

    public void SetSiteAllowlisted(string host, bool allowlisted)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return;
        }

        lock (_sync)
        {
            if (allowlisted)
            {
                _allowlist.Add(host.Trim());
            }
            else
            {
                _allowlist.Remove(host.Trim());
            }
        }
    }

    public IReadOnlyList<string> GetAllowlistSnapshot()
    {
        lock (_sync)
        {
            return [.. _allowlist.OrderBy(static h => h, StringComparer.OrdinalIgnoreCase)];
        }
    }

    public void ReloadCustomRules(IEnumerable<string> customRules, IEnumerable<string>? communityRules = null)
    {
        var merged = new HashSet<string>(BuiltInBlockedDomains, StringComparer.OrdinalIgnoreCase);
        merged.UnionWith(PopunderAndRedirectDomainSeeds);

        if (communityRules is not null)
        {
            foreach (var line in communityRules)
            {
                if (TryParseRuleDomain(line, out var domain))
                {
                    merged.Add(domain);
                }
            }
        }

        foreach (var line in customRules)
        {
            if (TryParseRuleDomain(line, out var domain))
            {
                merged.Add(domain);
            }
        }

        var frozen = merged.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        lock (_sync)
        {
            _blockedDomains = frozen;
            _domainLookup = frozen.GetAlternateLookup<ReadOnlySpan<char>>();
        }
    }

    public static AdBlockEngine LoadFromDisk(
        string customRulesPath,
        IEnumerable<string>? allowlist = null,
        string? communityRulesPath = null)
    {
        var combined = new List<string>();
        if (!string.IsNullOrEmpty(communityRulesPath) && File.Exists(communityRulesPath))
        {
            try
            {
                combined.AddRange(File.ReadLines(communityRulesPath));
            }
            catch
            {
                // Ignore transient file read error.
            }
        }

        if (File.Exists(customRulesPath))
        {
            try
            {
                combined.AddRange(File.ReadLines(customRulesPath));
            }
            catch
            {
                // Ignore transient file read error.
            }
        }

        return new AdBlockEngine(combined, allowlist);
    }

    public bool ShouldBlock(Uri requestUri, Uri? pageUri, bool isMainDocument)
    {
        if (isMainDocument)
        {
            return false;
        }

        if (requestUri.Scheme != Uri.UriSchemeHttp && requestUri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        var host = requestUri.Host;
        if (IsLocalHost(host))
        {
            return false;
        }

        if (IsPageAllowlisted(pageUri))
        {
            return false;
        }

        if (IsDomainBlocked(host.AsSpan()))
        {
            return true;
        }

        var pathAndQuery = requestUri.PathAndQuery.AsSpan();
        foreach (var pattern in BuiltInPathPatterns)
        {
            if (pathAndQuery.Contains(pattern.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // Catch rotating burner-domain In-Page Push / ad loader scripts on third-party origins
        if (pageUri is not null && !IsSameSiteHost(host, pageUri.Host))
        {
            foreach (var token in ThirdPartyIppScriptTokens)
            {
                if (pathAndQuery.Contains(token.AsSpan(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsSameSiteHost(string hostA, string hostB)
    {
        if (hostA.Equals(hostB, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return hostA.EndsWith("." + hostB, StringComparison.OrdinalIgnoreCase) ||
               hostB.EndsWith("." + hostA, StringComparison.OrdinalIgnoreCase);
    }

    public bool ShouldBlockPopup(Uri? targetUri, Uri? pageUri, bool isUserInitiated)
    {
        if (IsPageAllowlisted(pageUri))
        {
            return false;
        }

        if (!isUserInitiated)
        {
            return true;
        }

        if (targetUri is null)
        {
            return true;
        }

        if (targetUri.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase) ||
            targetUri.Scheme.Equals("javascript", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (targetUri.Scheme != Uri.UriSchemeHttp && targetUri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (IsLocalHost(targetUri.Host))
        {
            return false;
        }

        return IsDomainBlocked(targetUri.Host.AsSpan()) || HasRedirectTrapSignature(targetUri);
    }

    public bool ShouldBlockNavigationRedirect(
        Uri targetUri,
        Uri? currentPageUri,
        bool isUserInitiated,
        bool isRedirected,
        string? allowOnceHost)
    {
        if (targetUri.Scheme != Uri.UriSchemeHttp && targetUri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (IsLocalHost(targetUri.Host))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(allowOnceHost) &&
            targetUri.Host.Equals(allowOnceHost, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (IsPageAllowlisted(currentPageUri))
        {
            return false;
        }

        // Always intercept navigation to known popunder / malvertising / fake-link redirectors
        if (IsDomainInLookup(targetUri.Host.AsSpan(), _popunderLookup) || HasRedirectTrapSignature(targetUri))
        {
            return true;
        }

        // Block unsolicited automatic cross-origin redirects to ad/tracker networks
        if (!isUserInitiated && isRedirected)
        {
            var isCrossOrigin = currentPageUri is null ||
                                !currentPageUri.Host.Equals(targetUri.Host, StringComparison.OrdinalIgnoreCase);
            if (isCrossOrigin && IsDomainBlocked(targetUri.Host.AsSpan()))
            {
                return true;
            }
        }

        return false;
    }

    public static SurrogatePayload GetSurrogatePayload(Uri requestUri, CoreWebView2WebResourceContext context)
    {
        switch (context)
        {
            case CoreWebView2WebResourceContext.Script:
            {
                var url = requestUri.AbsoluteUri;
                if (url.Contains("adsbygoogle", StringComparison.OrdinalIgnoreCase))
                {
                    return new SurrogatePayload(200, "OK", "application/javascript; charset=utf-8", AdsByGoogleStubBytes);
                }

                if (url.Contains("gpt.js", StringComparison.OrdinalIgnoreCase) ||
                    url.Contains("googletag", StringComparison.OrdinalIgnoreCase))
                {
                    return new SurrogatePayload(200, "OK", "application/javascript; charset=utf-8", GoogleTagStubBytes);
                }

                if (url.Contains("gtag", StringComparison.OrdinalIgnoreCase) ||
                    url.Contains("analytics", StringComparison.OrdinalIgnoreCase) ||
                    url.Contains("/ga.js", StringComparison.OrdinalIgnoreCase))
                {
                    return new SurrogatePayload(200, "OK", "application/javascript; charset=utf-8", AnalyticsStubBytes);
                }

                if (url.Contains("fbevents", StringComparison.OrdinalIgnoreCase))
                {
                    return new SurrogatePayload(200, "OK", "application/javascript; charset=utf-8", FbEventsStubBytes);
                }

                if (url.Contains("blockadblock", StringComparison.OrdinalIgnoreCase) ||
                    url.Contains("fuckadblock", StringComparison.OrdinalIgnoreCase) ||
                    url.Contains("detectadblock", StringComparison.OrdinalIgnoreCase) ||
                    url.Contains("/ads.js", StringComparison.OrdinalIgnoreCase) ||
                    url.Contains("adframe", StringComparison.OrdinalIgnoreCase))
                {
                    return new SurrogatePayload(200, "OK", "application/javascript; charset=utf-8", AntiAdBlockShimBytes);
                }

                return new SurrogatePayload(200, "OK", "application/javascript; charset=utf-8", GenericScriptStubBytes);
            }

            case CoreWebView2WebResourceContext.Image:
                return new SurrogatePayload(200, "OK", "image/gif", TransparentGifBytes);

            case CoreWebView2WebResourceContext.Stylesheet:
                return new SurrogatePayload(200, "OK", "text/css; charset=utf-8", EmptyCssBytes);

            case CoreWebView2WebResourceContext.Document:
                return new SurrogatePayload(200, "OK", "text/html; charset=utf-8", EmptyHtmlBytes);

            case CoreWebView2WebResourceContext.XmlHttpRequest:
            case CoreWebView2WebResourceContext.Fetch:
            case CoreWebView2WebResourceContext.Ping:
            case CoreWebView2WebResourceContext.EventSource:
                return new SurrogatePayload(200, "OK", "application/json; charset=utf-8", EmptyJsonBytes);

            default:
                return new SurrogatePayload(200, "OK", "text/plain; charset=utf-8", []);
        }
    }

    public CoreWebView2WebResourceResponse CreateStealthResponse(
        CoreWebView2Environment environment,
        Uri requestUri,
        CoreWebView2WebResourceContext context)
    {
        var payload = GetSurrogatePayload(requestUri, context);
        var stream = new MemoryStream(payload.Body, writable: false);
        return environment.CreateWebResourceResponse(stream, payload.StatusCode, payload.ReasonPhrase, payload.BuildHeaders());
    }

    public string BuildStealthPreScript(bool adBlockEnabled, bool cosmeticEnabled, bool blockInPagePushAndPopups = true)
    {
        if (!adBlockEnabled)
        {
            return "window.__veloStealthActive=false;";
        }

        var allowlistSnapshot = GetAllowlistSnapshot();
        var allowJson = System.Text.Json.JsonSerializer.Serialize(allowlistSnapshot);
        var popunderJson = System.Text.Json.JsonSerializer.Serialize(PopunderAndRedirectDomainSeeds);

        return $$"""
            (() => {
                if (window.__veloStealthBooted) return;
                window.__veloStealthBooted = true;

                const host = (location.hostname || '').toLowerCase();
                if (!host || location.protocol === 'about:' || host === 'localhost' || host === '127.0.0.1' || host === 'velo.newtab') return;

                const ALLOWLIST = new Set({{allowJson}}.map(h => h.toLowerCase()));
                if (ALLOWLIST.has(host)) return;

                const BLOCK_IPP_POPUPS = {{(blockInPagePushAndPopups ? "true" : "false")}};

                const POP_DOMAINS = new Set({{popunderJson}});
                const REDIRECT_TOKENS = ['/afu.php', '/popunder', '/pop.js', '/clickunder', '/adclick', '/aclick', 'adurl=', 'popunder='];

                const isBlockedUrl = (raw) => {
                    if (!raw || typeof raw !== 'string') return false;
                    const lower = raw.trim().toLowerCase();
                    if (lower.startsWith('about:blank') || lower.startsWith('javascript:')) return true;
                    for (const tok of REDIRECT_TOKENS) {
                        if (lower.includes(tok)) return true;
                    }
                    try {
                        const u = new URL(raw, location.href);
                        let h = u.hostname.toLowerCase();
                        while (h) {
                            if (POP_DOMAINS.has(h)) return true;
                            const dot = h.indexOf('.');
                            if (dot < 0) break;
                            h = h.slice(dot + 1);
                        }
                    } catch {}
                    return false;
                };

                const reportBlocked = (kind, target) => {
                    try {
                        if (window.chrome && window.chrome.webview) {
                            window.chrome.webview.postMessage(JSON.stringify({
                                type: 'adblock-blocked',
                                kind: kind,
                                target: String(target || '')
                            }));
                        }
                    } catch {}
                };

                const showToast = (msg) => {
                    try {
                        const root = document.body || document.documentElement;
                        if (!root) return;
                        let toast = document.getElementById('__velo_shield_toast');
                        if (!toast) {
                            toast = document.createElement('div');
                            toast.id = '__velo_shield_toast';
                            toast.style.cssText = 'position:fixed;right:14px;bottom:14px;z-index:2147483647;background:#111111;color:#F4F3EE;border:1px solid #F24E1E;padding:7px 12px;font:600 11px/1.3 "Segoe UI",sans-serif;pointer-events:none;opacity:0;transition:opacity .18s ease;';
                            root.appendChild(toast);
                        }
                        toast.textContent = msg;
                        toast.style.opacity = '0.94';
                        clearTimeout(toast.__tid);
                        toast.__tid = setTimeout(() => { toast.style.opacity = '0'; }, 2200);
                    } catch {}
                };

                // 1. Stealth anti-adblock variable spoofing & BlockAdBlock/FuckAdBlock neutralization
                try {
                    window.canRunAds = true;
                    window.isAdBlockActive = false;
                    window.adblockDetected = false;
                    window.adblock = false;
                    window.noAdBlock = true;

                    function NeutralDetector() {
                        this._nd = [];
                        this.on = function (detected, fn) {
                            if (!detected && typeof fn === 'function') {
                                this._nd.push(fn);
                                try { fn(); } catch {}
                            }
                            return this;
                        };
                        this.onDetected = function () { return this; };
                        this.onNotDetected = function (fn) { return this.on(false, fn); };
                        this.check = function () {
                            for (let i = 0; i < this._nd.length; i++) { try { this._nd[i](); } catch {} }
                            return false;
                        };
                        this.setOption = function () { return this; };
                    }
                    const neutralInst = new NeutralDetector();
                    if (!window.BlockAdBlock) window.BlockAdBlock = NeutralDetector;
                    if (!window.FuckAdBlock) window.FuckAdBlock = NeutralDetector;
                    if (!window.blockAdBlock) window.blockAdBlock = neutralInst;
                    if (!window.fuckAdBlock) window.fuckAdBlock = neutralInst;
                } catch {}

                // 2. Non-detectable visual hiding (keeps offsetHeight = 1 and display != 'none' to confuse bait checks)
                if ({{(cosmeticEnabled ? "true" : "false")}}) {
                    const style = document.createElement('style');
                    style.id = 'velo-stealth-style';
                    style.textContent = `
                        ins.adsbygoogle,
                        [id^="google_ads_iframe"],
                        [id^="div-gpt-ad"],
                        [data-google-query-id],
                        iframe[src*="doubleclick.net"],
                        iframe[src*="googlesyndication.com"],
                        .taboola-container,
                        #taboola-below-article-thumbnails,
                        .OUTBRAIN,
                        .fc-ab-root {
                            opacity: 0 !important;
                            pointer-events: none !important;
                            position: fixed !important;
                            left: -9999px !important;
                            top: -9999px !important;
                            width: 1px !important;
                            height: 1px !important;
                            overflow: hidden !important;
                        }
                    `;
                    const attach = () => (document.head || document.documentElement)?.appendChild(style);
                    if (document.head || document.documentElement) attach();
                    else document.addEventListener('DOMContentLoaded', attach, { once: true });
                }

                // 3. Track genuine direct link/button clicks & wrap window.open against popups/popunders
                let lastDirectAnchorHost = '';
                let lastInteractiveClickTs = 0;

                const isOverlayTrap = (el) => {
                    if (!BLOCK_IPP_POPUPS || !el || el === document.body || el === document.documentElement) return false;
                    try {
                        const cs = getComputedStyle(el);
                        if (cs.position !== 'fixed' && cs.position !== 'absolute') return false;
                        const rect = el.getBoundingClientRect();
                        const vw = window.innerWidth || 1;
                        const vh = window.innerHeight || 1;
                        if (rect.width < vw * 0.45 || rect.height < vh * 0.45) return false;
                        const textLen = (el.innerText || '').trim().length;
                        const hasInputs = el.querySelector('input,textarea,select,video,form');
                        if (hasInputs) return false;
                        const z = parseInt(cs.zIndex, 10) || 0;
                        const op = parseFloat(cs.opacity);
                        const bg = cs.backgroundColor || '';
                        const transparentBg = bg === 'transparent' || bg === 'rgba(0, 0, 0, 0)';
                        return (op <= 0.12 && z >= 10) || (transparentBg && textLen === 0 && z >= 50) || (el.tagName === 'A' && textLen === 0);
                    } catch {
                        return false;
                    }
                };

                document.addEventListener('click', (e) => {
                    const target = e.target instanceof Element ? e.target : null;
                    if (!target) return;

                    // Check up to 3 ancestor levels for invisible click-jacking overlays
                    let probe = target;
                    for (let i = 0; i < 3 && probe; i++) {
                        if (isOverlayTrap(probe)) {
                            e.preventDefault();
                            e.stopImmediatePropagation();
                            probe.style.setProperty('display', 'none', 'important');
                            probe.style.setProperty('pointer-events', 'none', 'important');
                            reportBlocked('overlay', probe.tagName);
                            showToast('🛡 Removed invisible ad overlay');
                            return;
                        }
                        probe = probe.parentElement;
                    }

                    const anchor = target.closest('a[href]');
                    if (anchor) {
                        const href = anchor.getAttribute('href') || '';
                        const fullHref = anchor.href || href;
                        if (isBlockedUrl(fullHref)) {
                            e.preventDefault();
                            e.stopImmediatePropagation();
                            reportBlocked('fakelink', fullHref);
                            showToast('🛡 Blocked fake ad link');
                            return;
                        }
                        try { lastDirectAnchorHost = new URL(fullHref, location.href).hostname.toLowerCase(); } catch { lastDirectAnchorHost = ''; }
                        lastInteractiveClickTs = Date.now();
                        return;
                    }

                    const interactive = target.closest('button,[role="button"],input[type="submit"],input[type="button"]');
                    if (interactive) {
                        lastDirectAnchorHost = '';
                        lastInteractiveClickTs = Date.now();
                    } else {
                        lastDirectAnchorHost = '';
                        lastInteractiveClickTs = 0;
                    }
                }, true);

                const origOpen = window.open;
                window.open = function (url, target, features) {
                    if (!BLOCK_IPP_POPUPS) return origOpen.apply(window, arguments);
                    const u = typeof url === 'string' ? url : '';
                    let openHost = '';
                    try { openHost = u ? new URL(u, location.href).hostname.toLowerCase() : ''; } catch {}
                    const freshInteractiveClick = (Date.now() - lastInteractiveClickTs) < 900;
                    const anchorHijackMismatch =
                        lastDirectAnchorHost &&
                        openHost &&
                        lastDirectAnchorHost !== openHost;

                    if (isBlockedUrl(u) || !u || !freshInteractiveClick || anchorHijackMismatch) {
                        reportBlocked('popup', openHost || u || 'blank-popunder');
                        showToast('🛡 Blocked popup');
                        return {
                            closed: false,
                            focus: function () {},
                            blur: function () {},
                            close: function () { this.closed = true; },
                            postMessage: function () {},
                            document: { open: function () {}, write: function () {}, close: function () {} }
                        };
                    }
                    return origOpen.apply(window, arguments);
                };

                // 4. Web Push & ServiceWorker push guard
                try {
                    if (window.Notification) {
                        window.Notification.requestPermission = function (cb) {
                            reportBlocked('webpush', 'notification-prompt');
                            if (typeof cb === 'function') { try { cb('denied'); } catch {} }
                            return Promise.resolve('denied');
                        };
                    }
                    if (navigator.serviceWorker && typeof navigator.serviceWorker.register === 'function') {
                        const origSwReg = navigator.serviceWorker.register.bind(navigator.serviceWorker);
                        navigator.serviceWorker.register = function (scriptURL) {
                            const s = String(scriptURL || '');
                            const lower = s.toLowerCase();
                            let crossOriginSw = false;
                            try { crossOriginSw = new URL(s, location.href).hostname.toLowerCase() !== host; } catch {}
                            if (crossOriginSw || isBlockedUrl(s) || /(propeller|monetag|adsterra|notix|onesignal|push|ntfc|zoneid|ymid)/i.test(lower)) {
                                reportBlocked('webpush', s);
                                return Promise.reject(new DOMException('Blocked push worker', 'SecurityError'));
                            }
                            return origSwReg.apply(this, arguments);
                        };
                    }
                } catch {}

                // 5. Shadow DOM piercing + In-Page Push (IPP) + Anti-adblock modal neutralizer
                const NAG_PHRASES = [
                    'disable your ad blocker',
                    'disable your adblocker',
                    'turn off your ad blocker',
                    'turn off adblock',
                    'ad blocker detected',
                    'adblocker detected',
                    'using an ad blocker',
                    'detected an ad blocker',
                    'whitelist our site',
                    'allow ads to continue'
                ];
                const IPP_SCAM_RE = /(90%\s*off|upi\s*users|1\s+new\s+message|unread\s+message|claim\s+(your\s+)?(prize|reward|iphone)|click\s+allow|allow\s+notifications|your\s+device\s+is\s+infected|virus\s+detected|update\s+your\s+browser)/i;
                const COOKIE_SAFE_RE = /(cookie|gdpr|consent|privacy\s+policy|accept\s+all|manage\s+preferences)/i;

                const getRootDomain = (h) => {
                    const parts = (h || '').toLowerCase().split('.').filter(Boolean);
                    return parts.length >= 2 ? parts.slice(-2).join('.') : (h || '').toLowerCase();
                };
                const pageRootDomain = getRootDomain(host);
                const neutralized = new WeakSet();
                const trackedShadows = [];
                let scanPending = false;

                const hideAdNode = (node, kind, label) => {
                    if (!node || neutralized.has(node)) return;
                    neutralized.add(node);
                    try {
                        node.style.setProperty('display', 'none', 'important');
                        node.style.setProperty('visibility', 'hidden', 'important');
                        node.style.setProperty('opacity', '0', 'important');
                        node.style.setProperty('pointer-events', 'none', 'important');
                        node.style.setProperty('left', '-9999px', 'important');
                        reportBlocked(kind, label);
                    } catch {}
                };

                const hasExternalAdHref = (container) => {
                    try {
                        const links = container.querySelectorAll('a[href]');
                        for (let i = 0; i < links.length; i++) {
                            const href = links[i].href || '';
                            if (!href.startsWith('http')) continue;
                            if (isBlockedUrl(href)) return true;
                            const lh = new URL(href).hostname.toLowerCase();
                            if (getRootDomain(lh) !== pageRootDomain) return true;
                        }
                    } catch {}
                    return false;
                };

                const isInPagePushCard = (el, textSource, inShadow) => {
                    if (!BLOCK_IPP_POPUPS || !el || el.id === '__velo_shield_toast' || neutralized.has(el)) return false;
                    try {
                        const cs = getComputedStyle(el);
                        if (cs.display === 'none' || cs.visibility === 'hidden') return false;
                        if (cs.position !== 'fixed') return false;
                        const z = parseInt(cs.zIndex, 10) || 0;
                        if (z < 500) return false;
                        const r = el.getBoundingClientRect();
                        const vw = window.innerWidth || 1;
                        const vh = window.innerHeight || 1;
                        if (r.width < 150 || r.width > 560 || r.height < 70 || r.height > 540) return false;

                        const txt = (textSource || el.innerText || el.textContent || '').trim();
                        if (COOKIE_SAFE_RE.test(txt)) return false;

                        // Corner fixed third-party / srcdoc / blank ad iframe
                        if (el.tagName === 'IFRAME') {
                            const src = el.getAttribute('src') || '';
                            if (!src || src === 'about:blank' || isBlockedUrl(src) || el.hasAttribute('srcdoc')) return true;
                            try {
                                const ih = new URL(src, location.href).hostname.toLowerCase();
                                if (getRootDomain(ih) !== pageRootDomain) return true;
                            } catch {}
                        }

                        // Fake Messages / Reply / Like / View or promo scam push card
                        if (/\bmessages\b/i.test(txt) && (/\breply\b/i.test(txt) || /\blike\b/i.test(txt) || /\bview\b/i.test(txt))) {
                            return true;
                        }
                        if (IPP_SCAM_RE.test(txt)) {
                            return true;
                        }

                        // Fixed corner push card inside Shadow DOM or with third-party link + close/action controls
                        const nearCorner = r.top < 160 || r.bottom > vh - 160;
                        const rootNode = inShadow || el;
                        const btnCount = rootNode.querySelectorAll('button,[role="button"],a').length;
                        const hasClose = !!(rootNode.querySelector('[class*="close"],[id*="close"],[aria-label*="close" i]') || txt.includes('×') || txt.includes('✕'));
                        if (inShadow && z >= 999 && btnCount >= 1 && (hasClose || hasExternalAdHref(rootNode))) {
                            return true;
                        }
                        if (nearCorner && z >= 999 && hasClose && btnCount >= 2 && hasExternalAdHref(rootNode)) {
                            return true;
                        }
                    } catch {}
                    return false;
                };

                const scanContainer = (root, hostEl) => {
                    try {
                        const vw = window.innerWidth || 1;
                        const vh = window.innerHeight || 1;
                        const candidates = root.querySelectorAll('div,section,aside,article,iframe');

                        if (hostEl && isInPagePushCard(hostEl, root.textContent || '', root)) {
                            hideAdNode(hostEl, 'in-page-push', 'shadow-ipp');
                            return;
                        }

                        for (let i = 0; i < candidates.length; i++) {
                            const el = candidates[i];
                            if (neutralized.has(el)) continue;

                            if (isInPagePushCard(el, null, hostEl ? root : null)) {
                                hideAdNode(hostEl || el, 'in-page-push', el.tagName);
                                continue;
                            }

                            const cs = getComputedStyle(el);
                            if (cs.position !== 'fixed' || cs.display === 'none') continue;
                            const z = parseInt(cs.zIndex, 10) || 0;
                            if (z < 500) continue;
                            const r = el.getBoundingClientRect();
                            if (r.width < vw * 0.4 || r.height < vh * 0.35) continue;
                            const txt = (el.innerText || el.textContent || '').toLowerCase();
                            if (txt.length > 1500) continue;
                            if (NAG_PHRASES.some(p => txt.includes(p))) {
                                hideAdNode(el, 'anti-adblock', 'modal');
                                document.documentElement.style.setProperty('overflow', 'auto', 'important');
                                if (document.body) document.body.style.setProperty('overflow', 'auto', 'important');
                            }
                        }
                    } catch {}
                };

                const scanAll = () => {
                    scanPending = false;
                    scanContainer(document, null);
                    for (let i = trackedShadows.length - 1; i >= 0; i--) {
                        const entry = trackedShadows[i];
                        if (!entry.host.isConnected) {
                            trackedShadows.splice(i, 1);
                            continue;
                        }
                        scanContainer(entry.root, entry.host);
                    }
                };

                const scheduleScan = () => {
                    if (!scanPending) {
                        scanPending = true;
                        requestAnimationFrame(scanAll);
                    }
                };

                // Pierce open and closed Shadow DOMs created by ad/IPP scripts
                try {
                    const origAttachShadow = Element.prototype.attachShadow;
                    Element.prototype.attachShadow = function (init) {
                        const sr = origAttachShadow.call(this, init);
                        try {
                            trackedShadows.push({ host: this, root: sr });
                            if (window.MutationObserver) {
                                const sObs = new MutationObserver(scheduleScan);
                                sObs.observe(sr, { childList: true, subtree: true });
                            }
                            scheduleScan();
                        } catch {}
                        return sr;
                    };
                } catch {}

                const startObserver = () => {
                    const target = document.body || document.documentElement;
                    if (!target || !window.MutationObserver) return;
                    const obs = new MutationObserver(scheduleScan);
                    obs.observe(target, { childList: true, subtree: true });
                    // Two one-shot deferred scans catch delayed IPP scripts without idle polling
                    setTimeout(scanAll, 1000);
                    setTimeout(scanAll, 2800);
                };
                if (document.body) startObserver();
                else document.addEventListener('DOMContentLoaded', startObserver, { once: true });
            })();
            """;
    }

    public bool IsDomainBlocked(ReadOnlySpan<char> hostSpan)
    {
        lock (_sync)
        {
            return IsDomainInLookup(hostSpan, _domainLookup);
        }
    }

    private static bool IsDomainInLookup(
        ReadOnlySpan<char> hostSpan,
        FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> lookup)
    {
        if (hostSpan.IsEmpty)
        {
            return false;
        }

        hostSpan = hostSpan.Trim('.');
        if (hostSpan.IsEmpty)
        {
            return false;
        }

        while (true)
        {
            if (lookup.Contains(hostSpan))
            {
                return true;
            }

            var dotIndex = hostSpan.IndexOf('.');
            if (dotIndex < 0 || dotIndex >= hostSpan.Length - 1)
            {
                return false;
            }

            hostSpan = hostSpan[(dotIndex + 1)..];
        }
    }

    private bool IsPageAllowlisted(Uri? pageUri)
    {
        if (pageUri is null || string.IsNullOrEmpty(pageUri.Host))
        {
            return false;
        }

        lock (_sync)
        {
            return _allowlist.Contains(pageUri.Host);
        }
    }

    private static bool IsLocalHost(string? host) =>
        string.IsNullOrEmpty(host) ||
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("127.0.0.1", StringComparison.Ordinal) ||
        host.Equals("velo.newtab", StringComparison.OrdinalIgnoreCase);

    private static bool HasRedirectTrapSignature(Uri uri)
    {
        var pathAndQuery = uri.PathAndQuery.AsSpan();
        foreach (var token in RedirectPathPatterns)
        {
            if (pathAndQuery.Contains(token.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool TryParseRuleDomain(string? rawLine, out string domain)
    {
        domain = string.Empty;
        if (string.IsNullOrWhiteSpace(rawLine))
        {
            return false;
        }

        var line = rawLine.Trim();
        if (line.StartsWith('#') || line.StartsWith('!') || line.StartsWith('['))
        {
            return false;
        }

        if (line.StartsWith("||", StringComparison.Ordinal))
        {
            var body = line[2..];
            var end = body.IndexOfAny(['^', '/', '$', '*', ' ']);
            if (end >= 0)
            {
                body = body[..end];
            }

            if (IsValidDomainToken(body))
            {
                domain = body.ToLowerInvariant();
                return true;
            }

            return false;
        }

        if (line.StartsWith("0.0.0.0 ", StringComparison.Ordinal) ||
            line.StartsWith("0.0.0.0\t", StringComparison.Ordinal) ||
            line.StartsWith("127.0.0.1 ", StringComparison.Ordinal) ||
            line.StartsWith("127.0.0.1\t", StringComparison.Ordinal))
        {
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                var candidate = parts[1];
                var hashIdx = candidate.IndexOf('#');
                if (hashIdx >= 0)
                {
                    candidate = candidate[..hashIdx];
                }

                if (!candidate.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
                    IsValidDomainToken(candidate))
                {
                    domain = candidate.ToLowerInvariant();
                    return true;
                }
            }

            return false;
        }

        if (IsValidDomainToken(line))
        {
            domain = line.ToLowerInvariant();
            return true;
        }

        return false;
    }

    private static bool IsValidDomainToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 253 || !value.Contains('.'))
        {
            return false;
        }

        if (value.StartsWith('.') || value.EndsWith('.') || value.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (!(char.IsLetterOrDigit(ch) || ch is '.' or '-' or '_'))
            {
                return false;
            }
        }

        return true;
    }
}
