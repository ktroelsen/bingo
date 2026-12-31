using System.Net.Http.Json;
using System.Text.Json;
using NytaarsBingo.Api.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace NytaarsBingo.Tests;

public class TestClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

// Boots the real API against a throwaway App_Data dir, a clock the test can move, and no background sync.
public class BingoFactory : WebApplicationFactory<Program>
{
    public const string AdminCode = "test-code";
    public TestClock Clock { get; } = new(new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));
    /// <summary>kongehuset.dk: address → page. Anything else is a 404.</summary>
    public Dictionary<string, string> Site { get; } = [];
    readonly string _dataDir = Path.Combine(Path.GetTempPath(), "nytaarsbingo-tests", Guid.NewGuid().ToString("n"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Storage:DataDir", _dataDir);
        builder.UseSetting("Storage:WellKnownDir", Path.Combine(_dataDir, "well-known"));
        builder.UseSetting("Sync:Background", "false");
        builder.UseSetting("Admin:Code", AdminCode);
        builder.UseSetting("Auth:LoginAttemptsPerMinute", "1000");
        builder.UseSetting("Auth:FailedLoginsPerIp", "1000");
        builder.UseSetting("Auth:FailedLoginsTotal", "1000");
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<TimeProvider>(Clock);
            s.AddHttpClient("sources").ConfigurePrimaryHttpMessageHandler(() => new FakeSite(Site));
        });
    }

    public async Task<HttpClient> JoinedAsync(string name = "KT")
    {
        var client = CreateClient();
        (await client.PostAsJsonAsync("/api/auth/join", new { name })).EnsureSuccessStatusCode();
        return client;
    }

    public async Task<HttpClient> AdminAsync()
    {
        var client = await JoinedAsync("Dommer");
        (await client.PostAsJsonAsync("/api/auth/admin", new { code = AdminCode })).EnsureSuccessStatusCode();
        return client;
    }

    public static async Task<JsonElement> State(HttpClient c) => await c.GetFromJsonAsync<JsonElement>("/api/state");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_dataDir, recursive: true); } catch (IOException) { /* best effort */ }
    }
}

public class FakeSite(Dictionary<string, string> pages) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct) =>
        Task.FromResult(pages.TryGetValue(req.RequestUri!.ToString(), out var html)
            ? new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(html) }
            : new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
}
