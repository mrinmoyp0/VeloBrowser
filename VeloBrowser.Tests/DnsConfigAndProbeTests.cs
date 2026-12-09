using System.Buffers.Binary;
using System.Net;
using VeloBrowser.Models;
using VeloBrowser.Services;

namespace VeloBrowser.Tests;

public sealed class DnsConfigAndProbeTests
{
    [Fact]
    public void TryResolveDohTemplate_MapsKnownIpsAndPresets()
    {
        var cloudflareSettings = new BrowserSettings
        {
            DnsMode = DnsMode.SecureDoH,
            DnsProviderId = "cloudflare"
        };
        Assert.True(DnsConfigService.TryResolveDohTemplate(cloudflareSettings, out var cfUrl, out _));
        Assert.Equal("https://cloudflare-dns.com/dns-query", cfUrl);

        var customIpSettings = new BrowserSettings
        {
            DnsMode = DnsMode.SecureDoH,
            DnsProviderId = "custom",
            CustomDnsInput = "9.9.9.9"
        };
        Assert.True(DnsConfigService.TryResolveDohTemplate(customIpSettings, out var q9Url, out _));
        Assert.Equal("https://dns.quad9.net/dns-query", q9Url);
    }

    [Fact]
    public void TryNormalizeCustomDnsToDoh_RejectsUnsafeOrHttpUrls()
    {
        Assert.False(DnsConfigService.TryNormalizeCustomDnsToDoh("http://insecure.dns/dns-query", out _, out _));
        Assert.False(DnsConfigService.TryNormalizeCustomDnsToDoh("https://dns.example.com/dns-query\" --evil", out _, out _));
        Assert.False(DnsConfigService.TryNormalizeCustomDnsToDoh("192.168.1.50", out _, out var err));
        Assert.NotNull(err);
        Assert.True(DnsConfigService.TryNormalizeCustomDnsToDoh("https://dns.nextdns.io/abc123", out var clean, out _));
        Assert.Equal("https://dns.nextdns.io/abc123", clean);
    }

    [Fact]
    public void BuildAdditionalBrowserArguments_IncludesDohWhenEnabledAndLowResourceFlags()
    {
        var settings = new BrowserSettings
        {
            DnsMode = DnsMode.SecureDoH,
            DnsProviderId = "quad9"
        };

        var args = DnsConfigService.BuildAdditionalBrowserArguments(settings);
        Assert.Contains("--disable-background-networking", args);
        Assert.Contains("--dns-over-https-mode=secure", args);
        Assert.Contains("--dns-over-https-templates=\"https://dns.quad9.net/dns-query\"", args);
    }

    [Fact]
    public void DnsProbeService_BuildsValidPacketAndParsesIpv4Answer()
    {
        var query = DnsProbeService.BuildDnsQueryPacket("example.com", 0x1234);
        Assert.Equal(0x12, query[0]);
        Assert.Equal(0x34, query[1]);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16BigEndian(query.AsSpan(4, 2)));

        // Construct minimal response appending 1 answer pointing to question name (0xC0 0x0C) -> 93.184.216.34
        var response = new List<byte>(query);
        response[2] = 0x81;
        response[3] = 0x80;
        response[7] = 0x01; // ANCOUNT = 1

        response.AddRange(new byte[]
        {
            0xC0, 0x0C, // Name pointer to offset 12
            0x00, 0x01, // TYPE A
            0x00, 0x01, // CLASS IN
            0x00, 0x00, 0x01, 0x2C, // TTL
            0x00, 0x04, // RDLENGTH 4
            93, 184, 216, 34
        });

        var parsed = DnsProbeService.ParseDnsResponseAddresses([.. response]);
        Assert.Single(parsed);
        Assert.Equal("93.184.216.34", parsed[0]);
    }
}
