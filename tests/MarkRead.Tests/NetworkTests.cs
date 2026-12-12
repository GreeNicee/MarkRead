using System.Net;
using System.Net.Http.Headers;
using MarkRead.Core;
using Xunit;

namespace MarkRead.Tests;

public class NetworkTests
{
    sealed class Fixture(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => send(request, token);
    }

    static readonly Uri Page = new("https://docs.example.org/start#section");

    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("10.2.0.1", false)]
    [InlineData("169.254.1.2", false)]
    [InlineData("100.64.1.1", false)]
    [InlineData("::1", false)]
    [InlineData("::ffff:10.1.2.1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700:4700::1111", true)]
    public void ClassifiesAddressesWithoutConnecting(string address, bool expected) =>
        Assert.Equal(expected, WebPolicy.PublicAddress(IPAddress.Parse(address)));

    [Theory]
    [InlineData("https://docs.example.org/a", true)]
    [InlineData("http://docs.example.org/a", true)]
    [InlineData("https://name@docs.example.org/", false)]
    [InlineData("https://example.org:9000/", false)]
    [InlineData("https://printer.local/", false)]
    [InlineData("http://localhost/", false)]
    [InlineData("http://10.2.3.4/", false)]
    [InlineData("file:///readme.md", false)]
    [InlineData("mailto:person@example.org", false)]
    public void ChecksSchemeHostAndPort(string value, bool expected) =>
        Assert.Equal(expected, WebPolicy.Permitted(new Uri(value)));

    [Fact]
    public async Task ExtractsOnlyMetadataWithoutSendingDocumentInformation()
    {
        var fixture = new Fixture((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Null(request.Headers.Referrer);
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            Assert.Null(request.Content);
            Assert.Empty(request.RequestUri!.Fragment);
            return Task.FromResult(new HttpResponseMessage
            {
                Content = new StringContent("""
                    <head><title>Fallback</title>
                    <meta property='og:title' content='Чтение &amp; письмо'>
                    <meta name='description' content='  Краткое   описание. '></head>
                    <body>Не участвует</body>
                    """, System.Text.Encoding.UTF8, "text/html")
            });
        });
        using var remote = new RemoteContent(fixture);
        Assert.Equal(new LinkCard("docs.example.org", "Чтение & письмо", "Краткое описание."),
            await remote.CardAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FollowsRelativeImageRedirect()
    {
        int calls = 0;
        using var remote = new RemoteContent(new Fixture((request, _) =>
        {
            if (++calls == 1) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect)
            {
                Headers = { Location = new Uri("/photo.png", UriKind.Relative) }
            });
            Assert.Equal("/photo.png", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage
            {
                Content = new ByteArrayContent([1, 2]) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }
            });
        }));
        Assert.Equal(new byte[] { 1, 2 }, await remote.ImageAsync(Page, TestContext.Current.CancellationToken));
        Assert.Equal(2, calls);
    }

    [Theory]
    [InlineData("https://localhost/", 1)]
    [InlineData("http://docs.example.org/", 1)]
    [InlineData("/loop", 4)]
    public async Task ChecksEachRedirect(string destination, int count)
    {
        int calls = 0;
        using var remote = new RemoteContent(new Fixture((_, _) =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect)
            {
                Headers = { Location = new Uri(destination, UriKind.RelativeOrAbsolute) }
            });
        }));
        await Assert.ThrowsAsync<InvalidDataException>(() => remote.CardAsync(Page, TestContext.Current.CancellationToken));
        Assert.Equal(count, calls);
    }

    [Theory]
    [InlineData("image/png", Document.MaxImageBytes + 1)]
    [InlineData("text/html", 8)]
    public async Task RejectsWrongTypeOrLargeImage(string type, long length)
    {
        using var remote = new RemoteContent(new Fixture((_, _) =>
            Task.FromResult(new HttpResponseMessage
            {
                Content = new ByteArrayContent([0])
                {
                    Headers = { ContentType = new MediaTypeHeaderValue(type), ContentLength = length }
                }
            })));
        await Assert.ThrowsAsync<InvalidDataException>(() => remote.ImageAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StopsSlowRequests()
    {
        using var remote = new RemoteContent(new Fixture(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage();
        }), TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => remote.CardAsync(Page, TestContext.Current.CancellationToken));
    }
}
