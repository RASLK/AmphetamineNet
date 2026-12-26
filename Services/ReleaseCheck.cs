using System.Net;
using System.Text.Json;

namespace AmphetamineNet.Services;

internal static class ReleaseCheck
{
    internal const string ReleasesUrl = "https://github.com/RASLK/AmphetamineNet/releases/latest";
    internal static Version Current { get; } = new(typeof(ReleaseCheck).Assembly.GetName().Version!.ToString(3));

    private const string ApiUrl = "https://api.github.com/repos/RASLK/AmphetamineNet/releases/latest";
    private const string GitHubJson = "application/vnd.github+json";

    internal static Task<Version?> LatestAsync(CancellationToken token) => LatestAsync(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }, Current, token);

    internal static async Task<Version?> LatestAsync(HttpMessageHandler handler, Version current, CancellationToken token)
    {
        // ResponseContentRead applies both limits to the full HTTP response body.
        using var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 1024 * 1024
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AmphetamineNet");
        client.DefaultRequestHeaders.Accept.ParseAdd(GitHubJson);

        using var response = await client.GetAsync(ApiUrl, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new HttpRequestException("GitHub release request failed.", null, response.StatusCode);
        }

        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (!string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(mediaType, GitHubJson, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Invalid GitHub release response.");
        }

        await using var body = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        try
        {
            using var json = await JsonDocument.ParseAsync(body, new JsonDocumentOptions { AllowDuplicateProperties = false }, token).ConfigureAwait(false);
            var release = json.RootElement;
            if (release.ValueKind != JsonValueKind.Object ||
                !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("prerelease", out var prerelease) || prerelease.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("tag_name", out var tagName) || tagName.ValueKind != JsonValueKind.String ||
                !TryParseTag(tagName.GetString()!, out var latest))
            {
                throw new InvalidDataException("Invalid GitHub release response.");
            }

            return latest > current ? latest : null;
        }
        catch (JsonException)
        {
            throw new InvalidDataException("Invalid GitHub release response.");
        }
    }

    private static bool TryParseTag(string tag, out Version? version)
    {
        version = null;
        if (tag.Length == 0 || tag[0] != 'v')
        {
            return false;
        }

        var value = tag.AsSpan(1);
        return value.IndexOfAnyExcept("0123456789.") < 0 && Version.TryParse(value, out version) &&
               version.Build >= 0 && version.Revision == -1;
    }
}
