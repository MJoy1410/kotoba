using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using Kotoba.Application.Ai;

namespace Kotoba.Infrastructure.Ai;

// SSRF-guarded HTTP fetching for admin-triggered knowledge imports. Every hop re-validates the scheme
// and resolves DNS requiring all-public addresses; the pinned ConnectCallback in DI then connects only
// to a validated public IP, so a rebinding hostname cannot slip a private address past the check.
public static class AiIngestionHttp
{
    public const string ClientName = "ai-ingestion";

    private static readonly ConcurrentDictionary<string, IReadOnlyList<RobotsRule>> RobotsCache = new();

    public sealed record RobotsRule(string Path, bool Allow);

    public static bool IsPublicAddress(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return false;
        if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6Multicast) return false;

        var bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            if (bytes[0] == 10) return false;                                   // 10.0.0.0/8 private
            if (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) return false;   // 172.16.0.0/12 private
            if (bytes[0] == 192 && bytes[1] == 168) return false;               // 192.168.0.0/16 private
            if (bytes[0] == 169 && bytes[1] == 254) return false;               // 169.254.0.0/16 link-local
            if (bytes[0] == 100 && bytes[1] is >= 64 and <= 127) return false;  // 100.64.0.0/10 CGNAT
            if (bytes[0] == 0 || bytes[0] >= 224) return false;                 // "this network", multicast, reserved
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if ((bytes[0] & 0xFE) == 0xFC) return false;                        // fc00::/7 unique local
            return true;
        }

        return false;
    }

    public static async Task<string> GetStringAsync(IHttpClientFactory factory, Uri uri, int maxBytes, CancellationToken ct)
    {
        var client = factory.CreateClient(ClientName);
        var current = uri;
        for (var hop = 0; hop <= 3; hop++)
        {
            if (current.Scheme is not ("http" or "https"))
                throw new AiKnowledgeImportException("import.unsupported");
            await GuardHostAsync(current, ct);

            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

            if ((int)response.StatusCode is >= 300 and <= 399)
            {
                var location = response.Headers.Location;
                if (location is null || hop == 3)
                    throw new AiKnowledgeImportException("import.fetch_failed");
                current = new Uri(current, location);
                continue;
            }

            if (!response.IsSuccessStatusCode)
                throw new AiKnowledgeImportException("import.fetch_failed");

            var bytes = await ReadCappedAsync(response, maxBytes, ct);
            var encoding = EncodingOf(response);
            return encoding.GetString(bytes);
        }

        throw new AiKnowledgeImportException("import.fetch_failed");
    }

    // DNS is re-checked per request and the pinned handler below connects only to validated IPs where possible.
    private static async Task GuardHostAsync(Uri uri, CancellationToken ct)
    {
        IPAddress[] addresses;
        if (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var literal))
        {
            addresses = [literal];
        }
        else
        {
            try
            {
                addresses = await Dns.GetHostAddressesAsync(uri.Host, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception)
            {
                throw new AiKnowledgeImportException("import.fetch_failed");
            }
        }

        if (addresses.Length == 0 || addresses.Any(a => !IsPublicAddress(a)))
            throw new AiKnowledgeImportException("import.blocked");
    }

    private static async Task<byte[]> ReadCappedAsync(HttpResponseMessage response, int maxBytes, CancellationToken ct)
    {
        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var memory = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (memory.Length + read > maxBytes)
                throw new AiKnowledgeImportException("import.too_large");
            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }

    private static Encoding EncodingOf(HttpResponseMessage response)
    {
        var charset = response.Content.Headers.ContentType?.CharSet;
        if (!string.IsNullOrWhiteSpace(charset))
        {
            try { return Encoding.GetEncoding(charset); }
            catch (ArgumentException) { /* unknown charset falls back to UTF-8 */ }
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);
    }

    public static async Task<bool> IsAllowedByRobotsAsync(IHttpClientFactory factory, Uri uri, CancellationToken ct)
    {
        var origin = uri.GetLeftPart(UriPartial.Authority);
        if (!RobotsCache.TryGetValue(origin, out var rules))
        {
            rules = await FetchRobots(factory, uri, ct);
            rules = RobotsCache.GetOrAdd(origin, rules);
        }

        return IsAllowed(rules, uri.AbsolutePath);
    }

    private static async Task<IReadOnlyList<RobotsRule>> FetchRobots(IHttpClientFactory factory, Uri uri, CancellationToken ct)
    {
        try
        {
            var robotsUri = new Uri(uri.GetLeftPart(UriPartial.Authority) + "/robots.txt");
            var text = await GetStringAsync(factory, robotsUri, 512_000, ct);
            return ParseRobots(text);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            return [];   // robots.txt is advisory: a fetch failure never blocks the import
        }
    }

    // Parses the groups applying to "*" or our bot name. Group rules are merged; longest prefix wins.
    public static IReadOnlyList<RobotsRule> ParseRobots(string text)
    {
        var groups = new List<(List<string> Agents, List<RobotsRule> Rules)>();
        var agents = new List<string>();
        var rules = new List<RobotsRule>();
        var hasRules = false;
        foreach (var rawLine in (text ?? "").Split('\n'))
        {
            var line = rawLine.Split('#')[0].Trim();
            if (line.Length == 0)
            {
                if (agents.Count > 0) groups.Add((agents, rules));
                agents = []; rules = []; hasRules = false;
                continue;
            }

            var colon = line.IndexOf(':');
            if (colon < 0) continue;
            var field = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();
            if (field.Equals("user-agent", StringComparison.OrdinalIgnoreCase))
            {
                if (hasRules) { groups.Add((agents, rules)); agents = []; rules = []; hasRules = false; }
                agents.Add(value);
            }
            else if (field.Equals("disallow", StringComparison.OrdinalIgnoreCase) && value.Length > 0)
            {
                rules.Add(new RobotsRule(value, Allow: false)); hasRules = true;
            }
            else if (field.Equals("allow", StringComparison.OrdinalIgnoreCase) && value.Length > 0)
            {
                rules.Add(new RobotsRule(value, Allow: true)); hasRules = true;
            }
        }
        if (agents.Count > 0) groups.Add((agents, rules));

        return groups
            .Where(g => g.Agents.Any(a =>
                a.Equals("*", StringComparison.Ordinal)
                || a.Equals("kotobaknowledgebot", StringComparison.OrdinalIgnoreCase)))
            .SelectMany(g => g.Rules)
            .ToArray();
    }

    public static bool IsAllowed(IReadOnlyList<RobotsRule> rules, string path)
    {
        RobotsRule? best = null;
        foreach (var rule in rules)
        {
            if (!path.StartsWith(rule.Path, StringComparison.Ordinal)) continue;
            if (best is null || rule.Path.Length > best.Path.Length
                || (rule.Path.Length == best.Path.Length && rule.Allow)) best = rule;
        }

        return best?.Allow ?? true;
    }

    // Connects to the first DNS address that passes the public guard, so the socket never reaches a
    // private IP even if DNS answers differently between the guard check and the connect.
    public static async ValueTask<Stream> PinnedConnectCallback(SocketsHttpConnectionContext options, CancellationToken ct)
    {
        var endpoint = options.DnsEndPoint ?? throw new InvalidOperationException("blocked");
        var host = endpoint.Host;
        IPAddress[] addresses;
        if (IPAddress.TryParse(host.Trim('[', ']'), out var literal))
        {
            addresses = [literal];
        }
        else
        {
            try { addresses = await Dns.GetHostAddressesAsync(host, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception) { throw new InvalidOperationException("blocked"); }
        }

        var ip = addresses.FirstOrDefault(IsPublicAddress)
            ?? throw new InvalidOperationException("blocked");
        var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(ip, endpoint.Port), ct);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return new NetworkStream(socket, ownsSocket: true);
    }
}
