using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class ReleaseCheckTests
{
    private static readonly Version Current = new(1, 2, 3);

    [Fact]
    public async Task RequestsLatestReleaseWithoutCredentials()
    {
        var handler = new FakeHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://api.github.com/repos/RASLK/AmphetamineNet/releases/latest", request.RequestUri?.AbsoluteUri);
            Assert.Equal("AmphetamineNet", request.Headers.UserAgent.ToString());
            Assert.Equal("application/vnd.github+json", request.Headers.Accept.ToString());
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            Assert.Null(request.Content);
            return Task.FromResult(JsonResponse(StableRelease("v1.3.0"), "application/vnd.github+json"));
        });

        Assert.Equal(new Version(1, 3, 0), await ReleaseCheck.LatestAsync(handler, Current, CancellationToken.None));
        Assert.Equal("https://github.com/RASLK/AmphetamineNet/releases/latest", ReleaseCheck.ReleasesUrl);
    }

    [Fact]
    public void CurrentVersionUsesThreeAssemblyVersionComponents()
    {
        var assemblyVersion = typeof(ReleaseCheck).Assembly.GetName().Version!;

        Assert.Equal(new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build), ReleaseCheck.Current);
    }

    [Theory]
    [InlineData("v1.2.3", null)]
    [InlineData("v1.2.2", null)]
    [InlineData("v1.10.0", "1.10.0")]
    [InlineData("v01.02.04", "1.2.4")]
    public async Task ComparesStableVersionsNumerically(string tag, string? expected)
    {
        var latest = await CheckResponse(JsonResponse(StableRelease(tag)));

        Assert.Equal(expected, latest?.ToString());
    }

    [Theory]
    [InlineData("v1.2.4-rc.1")]
    [InlineData("v1.2.4+a")]
    [InlineData("v1.2")]
    [InlineData("v1.2.4.0")]
    [InlineData("1.2.4")]
    [InlineData("v1.2.+4")]
    [InlineData("v1.2.4 ")]
    [InlineData("v2147483648.0.0")]
    public async Task RejectsInvalidStableTags(string tag)
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => CheckResponse(JsonResponse(StableRelease(tag))));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{\"tag_name\":\"v1.2.4\"}")]
    [InlineData("{\"tag_name\":0,\"draft\":false,\"prerelease\":false}")]
    [InlineData("{\"tag_name\":\"v1.2.4\",\"draft\":true,\"prerelease\":false}")]
    [InlineData("{\"tag_name\":\"v1.2.4\",\"draft\":false,\"prerelease\":true}")]
    [InlineData("{\"tag_name\":\"v1.2.4\",\"draft\":false,\"prerelease\":\"false\"}")]
    [InlineData("{\"tag_name\":\"v1.2.4\",\"draft\":true,\"draft\":false,\"prerelease\":false}")]
    [InlineData("{")]
    public async Task RejectsUnexpectedReleaseResponses(string body)
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => CheckResponse(JsonResponse(body)));
    }

    [Fact]
    public async Task RejectsNonJsonMediaType()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => CheckResponse(JsonResponse(StableRelease("v1.2.4"), "text/html")));
    }

    [Theory]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.PartialContent)]
    public async Task TreatsOtherHttpStatusesAsUnknown(HttpStatusCode status)
    {
        var response = JsonResponse(StableRelease("v1.2.4"));
        response.StatusCode = status;
        response.Headers.Location = new Uri("https://example.invalid/");

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => CheckResponse(response));

        Assert.Equal(status, error.StatusCode);
    }

    [Fact]
    public async Task RejectsOversizedResponseWithoutContentLength()
    {
        var payload = Encoding.UTF8.GetBytes(StableRelease("v1.2.4").PadRight(2 * 1024 * 1024));
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamingContent((stream, token) => stream.WriteAsync(payload, token).AsTask())
        };

        await Assert.ThrowsAsync<HttpRequestException>(() => CheckResponse(response));
    }

    [Fact]
    public async Task CancelsWhileReceivingResponseBody()
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamingContent(async (_, token) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            })
        };
        var check = CheckResponse(response, cts.Token);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check);
    }

    private static string StableRelease(string tag) => $$"""{"tag_name":"{{tag}}","draft":false,"prerelease":false}""";

    private static HttpResponseMessage JsonResponse(string body, string mediaType = "application/json") => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, mediaType)
    };

    private static Task<Version?> CheckResponse(HttpResponseMessage response, CancellationToken token = default) =>
        ReleaseCheck.LatestAsync(new FakeHandler((_, _) => Task.FromResult(response)), Current, token);

    private sealed class FakeHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }

    private sealed class StreamingContent : HttpContent
    {
        private readonly Func<Stream, CancellationToken, Task> _write;

        internal StreamingContent(Func<Stream, CancellationToken, Task> write)
        {
            _write = write;
            Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => _write(stream, CancellationToken.None);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken) =>
            _write(stream, cancellationToken);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
