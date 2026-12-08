using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Kotoba.Infrastructure.Identity;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public sealed class BrowserAuthUiTests(GoogleProviderFixture provider) : IClassFixture<GoogleProviderFixture>
{
    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealAuthUiCoordinatesTabsAndHandlesOAuthAndSessionFailures()
    {
        var root = GoogleProviderFixture.Root;
        var frontend = Path.Combine(root, "frontend");
        using var pem = X509Certificate2.CreateFromPemFile(Path.Combine(frontend, ".certs/localhost.pem"), Path.Combine(frontend, ".certs/localhost.key"));
        using var certificate = X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pfx), null);
        await using var original = new KotobaApiFactory();
        await using var factory = original.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            { ["Web:AllowedOrigins:0"] = "https://localhost:5174" }));
            builder.ConfigureServices(services => services.PostConfigure<GoogleOptions>("Google", options =>
            {
                options.TokenEndpoint = provider.Url + "/token";
                options.UserInformationEndpoint = provider.Url + "/userinfo";
                options.Backchannel = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            }));
        });
        factory.UseKestrel(options => options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
        using var client = factory.CreateClient();
        var api = $"https://localhost:{client.BaseAddress!.Port}";
        var suffix = Guid.NewGuid().ToString("N");
        var email = $"Ui-{suffix}@example.test";
        var googleEmail = $"UiGoogle-{suffix}@example.test";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            _ = BrowserSessionTests.Context(scope.ServiceProvider);
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        }
        using var vite = BrowserSessionTests.StartNodeWithEnvironment(frontend,
            new Dictionary<string, string> { ["VITE_API_ORIGIN"] = api, ["KOTOBA_OAUTH_TEST_API"] = api },
            "node_modules/vite/bin/vite.js", "--port", "5174");
        var viteOutput = vite.StandardOutput.ReadToEndAsync();
        var viteError = vite.StandardError.ReadToEndAsync();
        try
        {
            await BrowserSessionTests.WaitForFrontendAsync(vite, viteError);
            using var browser = BrowserSessionTests.StartNodeWithEnvironment(frontend,
                new Dictionary<string, string> { ["NODE_EXTRA_CA_CERTS"] = Path.Combine(frontend, ".certs/localhost.pem") }, "tests/auth-ui-smoke.mjs");
            var output = browser.StandardOutput.ReadToEndAsync();
            var error = browser.StandardError.ReadToEndAsync();
            await browser.StandardInput.WriteAsync(JsonSerializer.Serialize(new
            {
                api, origin = "https://localhost:5174", email, googleEmail,
                password = $"ui-passphrase-{Guid.NewGuid():N}", artifacts = Path.Combine(root, "output/kot07-auth")
            }));
            browser.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(150));
            try { await browser.WaitForExitAsync(timeout.Token); }
            finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
            var failure = System.Text.RegularExpressions.Regex.Replace(await error, @"(?im)^.*(?:cookie:|authorization:).*$", "[credential header redacted]");
            Assert.True(browser.ExitCode == 0, $"Auth UI browser checks failed: {failure}");
            Assert.Contains("Auth UI browser checks passed", await output);
        }
        finally
        {
            if (!vite.HasExited) vite.Kill(entireProcessTree: true);
            await vite.WaitForExitAsync();
            _ = await viteOutput;
            _ = await viteError;
            await using var scope = factory.Services.CreateAsyncScope();
            var db = BrowserSessionTests.Context(scope.ServiceProvider);
            var ids = await db.Users.Where(row => row.Email == email || row.Email == googleEmail).Select(row => row.Id).ToArrayAsync();
            await db.RefreshTokens.Where(row => ids.Contains(row.UserId)).ExecuteDeleteAsync();
            await db.Users.Where(row => ids.Contains(row.Id)).ExecuteDeleteAsync();
        }
    }
}
