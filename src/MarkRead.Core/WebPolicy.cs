using System.Net;
using System.Net.Sockets;

namespace MarkRead.Core;

public static class WebPolicy
{
    static readonly string[] LocalSuffixes =
        [".localhost", ".local", ".lan", ".home", ".internal", ".arpa", ".onion", ".invalid", ".test"];
    static readonly IPNetwork[] ReservedV4 =
    [
        IPNetwork.Parse("0.0.0.0/8"), IPNetwork.Parse("10.0.0.0/8"), IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("127.0.0.0/8"), IPNetwork.Parse("169.254.0.0/16"), IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"), IPNetwork.Parse("192.0.2.0/24"), IPNetwork.Parse("192.88.99.0/24"),
        IPNetwork.Parse("192.168.0.0/16"), IPNetwork.Parse("198.18.0.0/15"), IPNetwork.Parse("198.51.100.0/24"),
        IPNetwork.Parse("203.0.113.0/24"), IPNetwork.Parse("224.0.0.0/3")
    ];
    static readonly IPNetwork GlobalV6 = IPNetwork.Parse("2000::/3");
    static readonly IPNetwork[] ReservedV6 =
    [
        IPNetwork.Parse("2001::/23"), IPNetwork.Parse("2001:db8::/32"),
        IPNetwork.Parse("2002::/16"), IPNetwork.Parse("3fff::/20")
    ];

    public static bool PublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => !ReservedV4.Any(block => block.Contains(address)),
            AddressFamily.InterNetworkV6 => address.ScopeId == 0 && GlobalV6.Contains(address)
                && !ReservedV6.Any(block => block.Contains(address)),
            _ => false
        };
    }

    static bool PublicName(string name) =>
        name.Contains('.') && !name.EndsWith('.') && !LocalSuffixes.Any(s => name.EndsWith(s, StringComparison.OrdinalIgnoreCase))
        && Uri.CheckHostName(name) == UriHostNameType.Dns && !IPAddress.TryParse(name, out _);

    public static bool Permitted(Uri url) =>
        url.IsAbsoluteUri && url.Scheme is "http" or "https" && url.IsDefaultPort
        && url.AbsoluteUri.Length <= 4096 && url.UserInfo.Length == 0
        && url.HostNameType == UriHostNameType.Dns && PublicName(url.IdnHost);

    internal static async Task<IPAddress[]> ResolveAsync(string name, CancellationToken token)
    {
        if (!PublicName(name)) throw new InvalidDataException("Ссылка недоступна.");
        // The trailing dot disables local DNS suffix search. Reject mixed public/private answers.
        var addresses = await Dns.GetHostAddressesAsync(name + ".", token);
        if (addresses.Length == 0 || !addresses.All(PublicAddress))
            throw new InvalidDataException("Адрес недоступен.");
        return addresses;
    }

    internal static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
    {
        var endpoint = context.DnsEndPoint;
        var addresses = await ResolveAsync(endpoint.Host, token);
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            // Connect to the checked addresses, never resolve the name a second time.
            await socket.ConnectAsync(addresses, endpoint.Port, token);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public static async Task<bool> CanOpenAsync(Uri target, CancellationToken token)
    {
        if (!Permitted(target)) return false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try { await ResolveAsync(target.IdnHost, timeout.Token); return true; }
        catch (Exception ex) when (ex is SocketException or InvalidDataException or OperationCanceledException)
        {
            return false;
        }
    }
}
