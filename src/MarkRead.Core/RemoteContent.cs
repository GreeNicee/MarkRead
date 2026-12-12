using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using HtmlAgilityPack;

[assembly: InternalsVisibleTo("MarkRead.Tests")]
[assembly: InternalsVisibleTo("MarkRead.Smoke")]

namespace MarkRead.Core;

public sealed record LinkCard(string Host, string Title, string Description)
{
    internal static LinkCard Parse(string host, string html)
    {
        var tree = new HtmlDocument
        {
            OptionMaxNestedChildNodes = 64, OptionReadEncoding = false, OptionStopperNodeName = "head"
        };
        tree.LoadHtml(html);
        var head = tree.DocumentNode.SelectSingleNode("//head") ?? tree.DocumentNode;
        var tags = head.Descendants("meta").ToList();

        string? Meta(string key) => tags.FirstOrDefault(tag => string.Equals(
            tag.GetAttributeValue("property", tag.GetAttributeValue("name", "")), key,
            StringComparison.OrdinalIgnoreCase))?.GetAttributeValue("content", null as string);

        string title = Clean(Meta("og:title") ?? head.Descendants("title").FirstOrDefault()?.InnerText, 120);
        var description = Clean(Meta("og:description") ?? Meta("description"), 260);
        return new(host, title.Length == 0 ? host : title, description);
    }

    static string Clean(string? value, int limit)
    {
        var text = WebUtility.HtmlDecode(value ?? "");
        var trimmed = new string(text.Where(c => char.GetUnicodeCategory(c)
            != System.Globalization.UnicodeCategory.Format).ToArray());
        var line = string.Join(' ', trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length > limit ? line[..limit] + "…" : line;
    }
}

public sealed class RemoteContent : IDisposable
{
    const int MaxRedirects = 3;
    const int HeadLimit = 96 * 1024;
    readonly HttpClient _client;
    readonly TimeSpan _timeout;

    public RemoteContent() : this(new SocketsHttpHandler
    {
        UseCookies = false, UseProxy = false, AllowAutoRedirect = false,
        Credentials = null, PreAuthenticate = false, ActivityHeadersPropagator = null,
        ConnectCallback = WebPolicy.ConnectAsync, ConnectTimeout = TimeSpan.FromSeconds(4),
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
        MaxResponseHeadersLength = 32, MaxResponseDrainSize = 0, MaxConnectionsPerServer = 3,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    }) { }

    internal RemoteContent(HttpMessageHandler handler, TimeSpan? timeout = null)
    {
        _client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _timeout = timeout ?? TimeSpan.FromSeconds(8);
    }

    public async Task<byte[]> ImageAsync(Uri url, CancellationToken token) =>
        (await FetchAsync(url, true, token).ConfigureAwait(false)).Data;

    public async Task<LinkCard> CardAsync(Uri url, CancellationToken token)
    {
        var (final, bytes, encoding) = await FetchAsync(url, false, token).ConfigureAwait(false);
        var codec = encoding?.Trim('"').ToLowerInvariant() switch
        {
            "iso-8859-1" => Encoding.Latin1,
            "utf-16" or "utf-16le" => Encoding.Unicode,
            _ => Encoding.UTF8
        };
        return LinkCard.Parse(final.IdnHost, codec.GetString(bytes));
    }

    async Task<(Uri Final, byte[] Data, string? Encoding)> FetchAsync(Uri url, bool image, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(_timeout);
        var ct = timeout.Token;
        for (int hop = 0; hop <= MaxRedirects; hop++)
        {
            if (!WebPolicy.Permitted(url)) throw new InvalidDataException("Адрес недоступен.");
            url = new UriBuilder(url) { Fragment = "" }.Uri;
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("MarkRead/0.1");
            request.Headers.Accept.ParseAdd(image ? "image/png, image/jpeg, image/webp, image/gif" : "text/html");
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                if (response.Headers.Location is not { } location)
                    throw new InvalidDataException("Нет адреса перенаправления.");
                var next = new Uri(url, location);
                if (url.Scheme == "https" && next.Scheme != "https")
                    throw new InvalidDataException("Не разрешён переход с HTTPS на HTTP.");
                url = next;
                continue;
            }

            response.EnsureSuccessStatusCode();
            var headers = response.Content.Headers;
            string? type = headers.ContentType?.MediaType?.ToLowerInvariant();
            if (image ? type is not ("image/png" or "image/jpeg" or "image/webp" or "image/gif")
                      : type is not ("text/html" or "application/xhtml+xml"))
                throw new InvalidDataException("Неподдерживаемый тип данных.");

            int limit = image ? Document.MaxImageBytes : HeadLimit;
            if (image && headers.ContentLength > limit) throw new InvalidDataException("Слишком большой файл.");
            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var result = new MemoryStream();
            var buffer = new byte[8192];
            while (result.Length < limit)
            {
                int count = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, limit - (int)result.Length)), ct)
                    .ConfigureAwait(false);
                if (count == 0) break;
                result.Write(buffer, 0, count);
            }
            if (image && result.Length == limit && await stream.ReadAsync(buffer.AsMemory(0, 1), ct) != 0)
                throw new InvalidDataException("Слишком большой файл.");
            return (url, result.ToArray(), headers.ContentType?.CharSet);
        }
        throw new InvalidDataException("Слишком много перенаправлений.");
    }

    public void Dispose() => _client.Dispose();
}
