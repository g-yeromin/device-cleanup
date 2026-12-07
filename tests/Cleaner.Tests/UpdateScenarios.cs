using System.Net;
using System.Text;
using Cleaner.Core;

internal static class UpdateScenarios
{
    public static async Task Run(Func<string, Func<Task>, Task> check)
    {
        await check("Update checks make no startup request and use only the fixed GitHub metadata endpoint", async () =>
        {
            var handler = new StubHandler((request, _) =>
            {
                Assert(request.Method == HttpMethod.Get && request.RequestUri == GitHubReleaseChecker.ApiEndpoint);
                Assert(request.Headers.UserAgent.ToString() == "DeviceCleanup/0.5.0");
                Assert(request.Headers.Authorization is null && request.Content is null && request.RequestUri!.Query == "");
                return Task.FromResult(Json("v0.5.1"));
            });
            using var checker = new GitHubReleaseChecker("0.5.0", handler);
            Assert(handler.Calls == 0);
            var release = await checker.CheckAsync();
            Assert(handler.Calls == 1 && release!.LatestVersion == new Version(0, 5, 1));
        });
        await check("Update versions are compared numerically and normalize the Windows revision", () =>
        {
            Assert(new UpdateRelease(new Version(0, 10, 0)).IsNewerThan(new Version(0, 9, 9, 0)));
            Assert(!new UpdateRelease(new Version(0, 5, 0)).IsNewerThan(new Version(0, 5, 0, 0)));
            Assert(!new UpdateRelease(new Version(0, 4, 2)).IsNewerThan(new Version(0, 5, 0)));
            Assert(new UpdateRelease(new Version(0, 5, 0, 1)).IsNewerThan(new Version(0, 5, 0)));
            return Task.CompletedTask;
        });
        await check("Draft and prerelease update metadata is never offered", async () =>
        {
            foreach (string flags in new[] { "\"draft\":true,\"prerelease\":false", "\"draft\":false,\"prerelease\":true" })
            {
                using var checker = Checker("{\"tag_name\":\"v99.0.0\"," + flags + "}");
                Assert(await checker.CheckAsync() is null);
            }
        });
        await check("Missing stable releases are handled without reporting an available update", async () =>
        {
            using var checker = new GitHubReleaseChecker("0.5.0", new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound))));
            Assert(await checker.CheckAsync() is null);
        });
        await check("Invalid update JSON, flags and tags are rejected", async () =>
        {
            foreach (string json in new[] { "not json", "[]", "{}", "{\"draft\":\"false\",\"prerelease\":false,\"tag_name\":\"v9.0.0\"}",
                "{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v9.0.0-beta\"}",
                "{\"draft\":false,\"prerelease\":false,\"tag_name\":\"https://example.invalid\"}" })
            {
                using var checker = Checker(json);
                var error = await Throws<UpdateCheckException>(() => checker.CheckAsync());
                Assert(error.Reason == UpdateFailure.InvalidResponse);
            }
        });
        await check("Rate limits are distinguished from malformed update metadata", async () =>
        {
            foreach (var status in new[] { HttpStatusCode.Forbidden, HttpStatusCode.TooManyRequests })
            {
                using var checker = new GitHubReleaseChecker("0.5.0", new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(status))));
                Assert((await Throws<UpdateCheckException>(() => checker.CheckAsync())).Reason == UpdateFailure.RateLimited);
            }
        });
        await check("Update HTTP failures and redirects are not accepted as release data", async () =>
        {
            foreach (var status in new[] { HttpStatusCode.InternalServerError, HttpStatusCode.Redirect })
            {
                using var checker = new GitHubReleaseChecker("0.5.0", new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(status))));
                await Throws<HttpRequestException>(() => checker.CheckAsync());
            }
        });
        await check("Update checks support cancellation", async () =>
        {
            using var cancellation = new CancellationTokenSource();
            using var checker = new GitHubReleaseChecker("0.5.0", new StubHandler(async (_, token) =>
            {
                cancellation.Cancel();
                await Task.Delay(Timeout.Infinite, token);
                return Json("v9.0.0");
            }));
            await Throws<OperationCanceledException>(() => checker.CheckAsync(cancellation.Token));
        });
        await check("Oversized release responses are bounded", async () =>
        {
            using var checker = Checker(new string('x', 256 * 1024 + 1));
            await Throws<HttpRequestException>(() => checker.CheckAsync());
        });
        await check("Untrusted release URLs cannot change the download destination", async () =>
        {
            using var checker = Checker("{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v9.0.0\",\"html_url\":\"https://example.invalid/run.exe\"}");
            Assert((await checker.CheckAsync())!.IsNewerThan(new Version(0, 5, 0)));
            Assert(GitHubReleaseChecker.ReleasePage.AbsoluteUri == "https://github.com/g-yeromin/device-cleanup/releases/latest");
        });
    }

    private static GitHubReleaseChecker Checker(string json) => new("0.5.0", new StubHandler((_, _) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") })));
    private static HttpResponseMessage Json(string tag) => new(HttpStatusCode.OK)
    { Content = new StringContent("{\"draft\":false,\"prerelease\":false,\"tag_name\":\"" + tag + "\"}") };
    private static void Assert(bool condition) { if (!condition) throw new InvalidOperationException("Update assertion failed."); }
    private static async Task<T> Throws<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T ex) { return ex; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }
    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        internal int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        { Calls++; return send(request, cancellationToken); }
    }
}
