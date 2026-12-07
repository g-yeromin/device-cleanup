using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Cleaner.Core;

public sealed record UpdateRelease(Version LatestVersion)
{
    public string DisplayVersion => LatestVersion.Revision > 0 ? LatestVersion.ToString(4) : LatestVersion.ToString(3);

    public bool IsNewerThan(Version installed) => Normalize(LatestVersion).CompareTo(Normalize(installed)) > 0;

    private static Version Normalize(Version version) => new(version.Major, version.Minor,
        Math.Max(0, version.Build), Math.Max(0, version.Revision));
}

public enum UpdateFailure { InvalidResponse, RateLimited }

public sealed class UpdateCheckException(UpdateFailure reason, Exception? inner = null)
    : Exception("The GitHub release check could not be completed.", inner)
{
    public UpdateFailure Reason { get; } = reason;
}

// Used only by the explicit Check for updates action. No startup or scheduled calls.
public sealed class GitHubReleaseChecker : IDisposable
{
    public static Uri ApiEndpoint { get; } = new("https://api.github.com/repos/g-yeromin/device-cleanup/releases/latest");
    // A fixed project URL is opened, never a URL supplied by release metadata.
    public static Uri ReleasePage { get; } = new("https://github.com/g-yeromin/device-cleanup/releases/latest");
    private readonly HttpClient _client;

    public GitHubReleaseChecker(string appVersion, HttpMessageHandler? handler = null)
    {
        _client = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 256 * 1024
        };
        _client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DeviceCleanup", appVersion));
        _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        _client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
    }

    public async Task<UpdateRelease?> CheckAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _client.GetAsync(ApiEndpoint, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            throw new UpdateCheckException(UpdateFailure.RateLimited);
        response.EnsureSuccessStatusCode();
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("draft", out var draft) || draft.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !root.TryGetProperty("prerelease", out var prerelease) || prerelease.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new UpdateCheckException(UpdateFailure.InvalidResponse);
            if (draft.GetBoolean() || prerelease.GetBoolean()) return null;
            if (!root.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String)
                throw new UpdateCheckException(UpdateFailure.InvalidResponse);
            string value = tag.GetString() ?? "";
            if (value.Length > 80) throw new UpdateCheckException(UpdateFailure.InvalidResponse);
            if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];
            if (!Version.TryParse(value, out var version) || version.Build < 0)
                throw new UpdateCheckException(UpdateFailure.InvalidResponse);
            return new UpdateRelease(version);
        }
        catch (JsonException ex) { throw new UpdateCheckException(UpdateFailure.InvalidResponse, ex); }
    }

    public void Dispose() => _client.Dispose();
}
