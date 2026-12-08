using System.Diagnostics;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public sealed class BrowserSessionTests
{
    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealChromeUsesHttpsHttpOnlyCookieAcrossFrontendAndApi()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Directory.Build.props"))) root = root.Parent;
        Assert.NotNull(root);
        var frontend = Path.Combine(root.FullName, "frontend");
        using var certificate = X509Certificate2.CreateFromPemFile(Path.Combine(frontend, ".certs/localhost.pem"), Path.Combine(frontend, ".certs/localhost.key"));
        // Windows Schannel needs a persisted PFX-backed key rather than a PEM ephemeral key.
        using var serverCertificate = X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
        await using var baseFactory = new KotobaApiFactory();
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Web:AllowedOrigins:0"] = "https://localhost:5174" })));
        factory.UseKestrel(options => options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(serverCertificate)));
        using var client = factory.CreateClient();
        var api = $"https://localhost:{client.BaseAddress!.Port}";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = Context(scope.ServiceProvider);
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        }
        var email = $"Browser-{Guid.NewGuid():N}@example.test";
        using var vite = StartNode(frontend, "node_modules/vite/bin/vite.js", "--port", "5174");
        var viteOutput = vite.StandardOutput.ReadToEndAsync();
        var viteError = vite.StandardError.ReadToEndAsync();
        try
        {
            await WaitForFrontendAsync(vite);
            using var browser = StartNode(frontend, "tests/auth-cookie-smoke.mjs");
            var output = browser.StandardOutput.ReadToEndAsync();
            var error = browser.StandardError.ReadToEndAsync();
            await browser.StandardInput.WriteAsync(JsonSerializer.Serialize(new
            {
                api, origin = "https://localhost:5174", email, password = $"browser-passphrase-{Guid.NewGuid():N}"
            }));
            browser.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            try { await browser.WaitForExitAsync(timeout.Token); }
            finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
            Assert.True(browser.ExitCode == 0, $"Browser smoke failed: {await error}");
            Assert.Contains("Browser HTTPS cookie smoke passed", await output);
        }
        finally
        {
            if (!vite.HasExited) vite.Kill(entireProcessTree: true);
            await vite.WaitForExitAsync();
            _ = await viteOutput;
            _ = await viteError;
            await using var scope = factory.Services.CreateAsyncScope();
            var context = Context(scope.ServiceProvider);
            var ids = await context.Users.Where(user => user.Email == email).Select(user => user.Id).ToArrayAsync();
            await context.RefreshTokens.Where(row => ids.Contains(row.UserId)).ExecuteDeleteAsync();
            await context.Users.Where(user => ids.Contains(user.Id)).ExecuteDeleteAsync();
        }
    }

    private static Process StartNode(string directory, params string[] arguments)
    {
        var info = new ProcessStartInfo("node")
        {
            WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        return Process.Start(info) ?? throw new InvalidOperationException("Unable to start browser test process.");
    }

    private static async Task WaitForFrontendAsync(Process vite)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        for (var attempt = 0; attempt < 40; attempt++)
        {
            Assert.False(vite.HasExited, "Test Vite server exited. Port 5174 must be free and HTTPS dev certificate installed.");
            try
            {
                using var response = await client.GetAsync("https://localhost:5174");
                if (response.IsSuccessStatusCode) return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(250);
        }
        throw new InvalidOperationException("HTTPS frontend did not start. See README HTTPS prerequisites.");
    }

    private static KotobaDbContext Context(IServiceProvider services)
    {
        var context = services.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, context.Database.GetDbConnection().Database);
        return context;
    }
}
