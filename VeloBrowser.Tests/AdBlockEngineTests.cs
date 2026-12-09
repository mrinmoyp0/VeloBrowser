using System.IO;
using Microsoft.Web.WebView2.Core;
using VeloBrowser.Services;

namespace VeloBrowser.Tests;

public sealed class AdBlockEngineTests
{
    [Fact]
    public void ShouldBlock_MatchesExactAndSubdomainAdHosts()
    {
        var engine = new AdBlockEngine();
        var page = new Uri("https://news.example.com/");

        Assert.True(engine.ShouldBlock(new Uri("https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js"), page, false));
        Assert.True(engine.ShouldBlock(new Uri("https://sub.ads.doubleclick.net/pixel.gif"), page, false));
        Assert.False(engine.ShouldBlock(new Uri("https://cdn.example.com/app.js"), page, false));
    }

    [Fact]
    public void ShouldBlock_NeverBlocksMainDocumentOrLocalhostOrAllowlistedSite()
    {
        var engine = new AdBlockEngine(allowlist: ["trusted.example.org"]);
        var trustedPage = new Uri("https://trusted.example.org/article");
        var normalPage = new Uri("https://other.example.org/article");

        Assert.False(engine.ShouldBlock(new Uri("https://doubleclick.net/"), normalPage, isMainDocument: true));
        Assert.False(engine.ShouldBlock(new Uri("http://localhost:3000/pagead/test.js"), normalPage, isMainDocument: false));
        Assert.False(engine.ShouldBlock(new Uri("https://doubleclick.net/ad.js"), trustedPage, isMainDocument: false));
    }

    [Fact]
    public void TryParseRuleDomain_ParsesAdblockHostsAndPlainRules()
    {
        Assert.True(AdBlockEngine.TryParseRuleDomain("||ads.custom-site.com^$third-party", out var d1));
        Assert.Equal("ads.custom-site.com", d1);

        Assert.True(AdBlockEngine.TryParseRuleDomain("0.0.0.0 tracker.example.net # comment", out var d2));
        Assert.Equal("tracker.example.net", d2);

        Assert.True(AdBlockEngine.TryParseRuleDomain("telemetry.badsite.org", out var d3));
        Assert.Equal("telemetry.badsite.org", d3);

        Assert.False(AdBlockEngine.TryParseRuleDomain("! comment line", out _));
        Assert.False(AdBlockEngine.TryParseRuleDomain("127.0.0.1 localhost", out _));
    }

    [Fact]
    public void ShouldBlock_DetectsCustomRulesAndPathPatterns()
    {
        var engine = new AdBlockEngine(["||customads.example^"]);
        var page = new Uri("https://site.org/");

        Assert.True(engine.ShouldBlock(new Uri("https://cdn.customads.example/banner.png"), page, false));
        Assert.True(engine.ShouldBlock(new Uri("https://site.org/adserver/banner.js"), page, false));
    }

    [Fact]
    public void GetSurrogatePayload_Returns200OkInertShimsInsteadOf403()
    {
        var adsByGoogle = AdBlockEngine.GetSurrogatePayload(
            new Uri("https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js"),
            CoreWebView2WebResourceContext.Script);
        Assert.Equal(200, adsByGoogle.StatusCode);
        Assert.Contains("adsbygoogle", System.Text.Encoding.UTF8.GetString(adsByGoogle.Body));

        var blockAdBlock = AdBlockEngine.GetSurrogatePayload(
            new Uri("https://blockadblock.com/blockadblock.js"),
            CoreWebView2WebResourceContext.Script);
        Assert.Equal(200, blockAdBlock.StatusCode);
        var babText = System.Text.Encoding.UTF8.GetString(blockAdBlock.Body);
        Assert.Contains("onNotDetected", babText);
        Assert.Contains("canRunAds=true", babText);

        var gpt = AdBlockEngine.GetSurrogatePayload(
            new Uri("https://securepubads.g.doubleclick.net/tag/js/gpt.js"),
            CoreWebView2WebResourceContext.Script);
        Assert.Equal(200, gpt.StatusCode);
        Assert.Contains("googletag", System.Text.Encoding.UTF8.GetString(gpt.Body));

        var img = AdBlockEngine.GetSurrogatePayload(
            new Uri("https://pixel.facebook.com/tr"),
            CoreWebView2WebResourceContext.Image);
        Assert.Equal(200, img.StatusCode);
        Assert.Equal("image/gif", img.ContentType);
        Assert.Equal(43, img.Body.Length);

        var xhr = AdBlockEngine.GetSurrogatePayload(
            new Uri("https://google-analytics.com/collect"),
            CoreWebView2WebResourceContext.XmlHttpRequest);
        Assert.Equal(200, xhr.StatusCode);
        Assert.Equal("{}", System.Text.Encoding.UTF8.GetString(xhr.Body));
    }

    [Fact]
    public void ShouldBlockPopup_BlocksUnsolicitedAndAdPopupsAllowsLegitUserPopups()
    {
        var engine = new AdBlockEngine(allowlist: ["trusted.example"]);
        var page = new Uri("https://streaming.example/watch");
        var trustedPage = new Uri("https://trusted.example/app");

        Assert.True(engine.ShouldBlockPopup(new Uri("https://legit.example/auth"), page, isUserInitiated: false));
        Assert.True(engine.ShouldBlockPopup(new Uri("about:blank"), page, isUserInitiated: true));
        Assert.True(engine.ShouldBlockPopup(new Uri("https://popads.net/pop.html"), page, isUserInitiated: true));
        Assert.True(engine.ShouldBlockPopup(new Uri("https://cdn.example/afu.php?zone=12"), page, isUserInitiated: true));

        Assert.False(engine.ShouldBlockPopup(new Uri("https://github.com/login/oauth/authorize"), page, isUserInitiated: true));
        Assert.False(engine.ShouldBlockPopup(new Uri("https://popads.net/pop.html"), trustedPage, isUserInitiated: false));
    }

    [Fact]
    public void ShouldBlockNavigationRedirect_BlocksFakeLinksAndUnsolicitedAdRedirects()
    {
        var engine = new AdBlockEngine();
        var currentPage = new Uri("https://download-site.example/item");

        Assert.True(engine.ShouldBlockNavigationRedirect(
            new Uri("https://propellerads.com/redirect"),
            currentPage,
            isUserInitiated: true,
            isRedirected: false,
            allowOnceHost: null));

        Assert.True(engine.ShouldBlockNavigationRedirect(
            new Uri("https://random-cdn.example/afu.php?z=1"),
            currentPage,
            isUserInitiated: true,
            isRedirected: false,
            allowOnceHost: null));

        Assert.True(engine.ShouldBlockNavigationRedirect(
            new Uri("https://doubleclick.net/track"),
            currentPage,
            isUserInitiated: false,
            isRedirected: true,
            allowOnceHost: null));

        Assert.False(engine.ShouldBlockNavigationRedirect(
            new Uri("https://propellerads.com/redirect"),
            currentPage,
            isUserInitiated: true,
            isRedirected: false,
            allowOnceHost: "propellerads.com"));

        Assert.False(engine.ShouldBlockNavigationRedirect(
            new Uri("https://github.com/dotnet/runtime"),
            currentPage,
            isUserInitiated: true,
            isRedirected: false,
            allowOnceHost: null));
    }

    [Fact]
    public void BuildStealthPreScript_IncludesAntiDetectAndPopupGuards()
    {
        var engine = new AdBlockEngine(allowlist: ["allowed.example"]);
        var script = engine.BuildStealthPreScript(adBlockEnabled: true, cosmeticEnabled: true);

        Assert.Contains("canRunAds = true", script);
        Assert.Contains("NeutralDetector", script);
        Assert.Contains("window.open = function", script);
        Assert.Contains("attachShadow", script);
        Assert.Contains("isInPagePushCard", script);
        Assert.Contains("Notification.requestPermission", script);
        Assert.Contains("opacity: 0 !important", script);
        Assert.DoesNotContain("display: none !important", script);
        Assert.Contains("allowed.example", script);
    }

    [Fact]
    public void ShouldBlock_DetectsRotatingThirdPartyInPagePushLoadersWithoutSameSiteFalsePositive()
    {
        var engine = new AdBlockEngine();
        var page = new Uri("https://streaming-site.example/watch");

        // Rotating unknown burner domain using known IPP / Monetag / Adsterra / Propeller paths
        Assert.True(engine.ShouldBlock(new Uri("https://burner123.xyz/pfe/current/tag.min.js?zoneid=45123"), page, false));
        Assert.True(engine.ShouldBlock(new Uri("https://cdn-rotate.net/invoke.js"), page, false));
        Assert.True(engine.ShouldBlock(new Uri("https://push-burner.info/inpage/widget.js"), page, false));

        // Same-origin script with /invoke.js should NOT be false-positive blocked
        Assert.False(engine.ShouldBlock(new Uri("https://streaming-site.example/invoke.js"), page, false));
    }

    [Fact]
    public void LoadFromDisk_MergesCommunityAndCustomRuleFiles()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "VeloIppTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var community = Path.Combine(tempDir, "community.txt");
            var custom = Path.Combine(tempDir, "custom.txt");
            File.WriteAllLines(community, ["0.0.0.0 community-ipp.example", "||burner-push.net^"]);
            File.WriteAllLines(custom, ["custom-annoyance.org"]);

            var engine = AdBlockEngine.LoadFromDisk(custom, null, community);
            var page = new Uri("https://news.example/");

            Assert.True(engine.ShouldBlock(new Uri("https://community-ipp.example/ad.js"), page, false));
            Assert.True(engine.ShouldBlock(new Uri("https://sub.burner-push.net/pop.js"), page, false));
            Assert.True(engine.ShouldBlock(new Uri("https://custom-annoyance.org/banner.png"), page, false));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
