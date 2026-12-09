using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;

namespace VeloBrowser.Services;

public sealed record DnsProbeResult(
    bool Success,
    string EndpointLabel,
    long LatencyMs,
    IReadOnlyList<string> ResolvedAddresses,
    string Message
);

public static class DnsProbeService
{
    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    public static byte[] BuildDnsQueryPacket(string hostname, ushort transactionId = 0x1A2B)
    {
        var labels = hostname.Trim('.').Split('.', StringSplitOptions.RemoveEmptyEntries);
        var estimatedLen = 12 + hostname.Length + 6;
        var packet = new List<byte>(estimatedLen);

        // Header
        packet.Add((byte)(transactionId >> 8));
        packet.Add((byte)(transactionId & 0xFF));
        packet.Add(0x01); // RD = 1
        packet.Add(0x00);
        packet.Add(0x00);
        packet.Add(0x01); // QDCOUNT = 1
        packet.AddRange(new byte[6]); // ANCOUNT, NSCOUNT, ARCOUNT = 0

        foreach (var label in labels)
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            packet.Add((byte)bytes.Length);
            packet.AddRange(bytes);
        }

        packet.Add(0x00); // root label
        packet.Add(0x00);
        packet.Add(0x01); // QTYPE = A
        packet.Add(0x00);
        packet.Add(0x01); // QCLASS = IN

        return [.. packet];
    }

    public static IReadOnlyList<string> ParseDnsResponseAddresses(ReadOnlySpan<byte> response)
    {
        if (response.Length < 12)
        {
            return [];
        }

        var qdCount = BinaryPrimitives.ReadUInt16BigEndian(response.Slice(4, 2));
        var anCount = BinaryPrimitives.ReadUInt16BigEndian(response.Slice(6, 2));
        var offset = 12;

        // Skip questions
        for (var q = 0; q < qdCount; q++)
        {
            if (!TrySkipDnsName(response, ref offset) || offset + 4 > response.Length)
            {
                return [];
            }

            offset += 4;
        }

        var addresses = new List<string>();
        for (var a = 0; a < anCount; a++)
        {
            if (!TrySkipDnsName(response, ref offset) || offset + 10 > response.Length)
            {
                break;
            }

            var type = BinaryPrimitives.ReadUInt16BigEndian(response.Slice(offset, 2));
            var rdLength = BinaryPrimitives.ReadUInt16BigEndian(response.Slice(offset + 8, 2));
            offset += 10;

            if (offset + rdLength > response.Length)
            {
                break;
            }

            if (type == 1 && rdLength == 4)
            {
                addresses.Add(new IPAddress(response.Slice(offset, 4)).ToString());
            }
            else if (type == 28 && rdLength == 16)
            {
                addresses.Add(new IPAddress(response.Slice(offset, 16)).ToString());
            }

            offset += rdLength;
        }

        return addresses;
    }

    public static async Task<DnsProbeResult> ProbeDohAsync(string dohTemplate, string testHost = "example.com", CancellationToken ct = default)
    {
        var cleanUrl = dohTemplate.Replace("{?dns}", "", StringComparison.OrdinalIgnoreCase);
        if (!Uri.TryCreate(cleanUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return new DnsProbeResult(false, dohTemplate, 0, [], "Invalid HTTPS DoH URL.");
        }

        var queryBytes = BuildDnsQueryPacket(testHost);
        var sw = Stopwatch.StartNew();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, uri);
            request.Content = new ByteArrayContent(queryBytes);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/dns-message");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-message"));

            using var response = await SharedHttpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                return new DnsProbeResult(false, uri.Host, sw.ElapsedMilliseconds, [], $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
            }

            var payload = await response.Content.ReadAsByteArrayAsync(ct);
            sw.Stop();
            var ips = ParseDnsResponseAddresses(payload);
            return ips.Count > 0
                ? new DnsProbeResult(true, uri.Host, sw.ElapsedMilliseconds, ips, $"Resolved {testHost} in {sw.ElapsedMilliseconds} ms")
                : new DnsProbeResult(false, uri.Host, sw.ElapsedMilliseconds, [], "DoH responded without A/AAAA records.");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new DnsProbeResult(false, uri.Host, sw.ElapsedMilliseconds, [], ex.Message);
        }
    }

    public static async Task<DnsProbeResult> ProbeUdpAsync(IPAddress dnsServerIp, string testHost = "example.com", CancellationToken ct = default)
    {
        var queryBytes = BuildDnsQueryPacket(testHost);
        var sw = Stopwatch.StartNew();
        try
        {
            using var udp = new UdpClient(dnsServerIp.AddressFamily);
            udp.Client.ReceiveTimeout = 3000;
            await udp.SendAsync(queryBytes, new IPEndPoint(dnsServerIp, 53), ct);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));
            var received = await udp.ReceiveAsync(timeoutCts.Token);
            sw.Stop();
            var ips = ParseDnsResponseAddresses(received.Buffer);
            return ips.Count > 0
                ? new DnsProbeResult(true, dnsServerIp.ToString(), sw.ElapsedMilliseconds, ips, $"UDP DNS resolved {testHost} in {sw.ElapsedMilliseconds} ms")
                : new DnsProbeResult(false, dnsServerIp.ToString(), sw.ElapsedMilliseconds, [], "UDP DNS returned no records.");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new DnsProbeResult(false, dnsServerIp.ToString(), sw.ElapsedMilliseconds, [], ex.Message);
        }
    }

    private static bool TrySkipDnsName(ReadOnlySpan<byte> packet, ref int offset)
    {
        var jumped = false;
        var guard = 0;
        while (offset < packet.Length && guard++ < 64)
        {
            var len = packet[offset];
            if (len == 0)
            {
                offset++;
                return true;
            }

            if ((len & 0xC0) == 0xC0)
            {
                if (offset + 1 >= packet.Length)
                {
                    return false;
                }

                offset += 2;
                jumped = true;
                break;
            }

            offset += 1 + len;
        }

        return jumped || offset <= packet.Length;
    }
}
