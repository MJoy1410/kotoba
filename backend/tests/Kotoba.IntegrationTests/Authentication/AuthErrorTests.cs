using System.Net;
using System.Text;
using System.Text.Json;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Register;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Kotoba.IntegrationTests.Authentication;

public sealed class AuthErrorTests(KotobaApiFactory factory) : IClassFixture<KotobaApiFactory>
{
    [Theory]
    [InlineData("{", "application/json", 400, "invalid_request")]
    [InlineData("", "application/json", 400, "invalid_request")]
    [InlineData("null", "application/json", 400, "invalid_request")]
    [InlineData("{}", "text/plain", 415, "unsupported_media_type")]
    public async Task BindingErrorsHaveSafeProblemDetails(string body, string contentType, int status, string code)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/auth/register", new StringContent(body, Encoding.UTF8, contentType));
        Assert.Equal(status, (int)response.StatusCode);
        await AssertProblemAsync(response, code);
    }

    [Fact]
    public async Task UnexpectedFailureDoesNotExposeExceptionOrInput()
    {
        using var logs = new CapturedLogs();
        using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILoggerProvider>(logs);
            services.RemoveAll<IUserRegistration>();
            services.AddScoped<IUserRegistration, BrokenRegistration>();
        }));
        using var client = broken.CreateClient();
        using var response = await client.PostAsync("/api/auth/register", new StringContent(
            "{\"email\":\"error@example.test\",\"password\":\"private-password-marker\",\"displayName\":\"Error\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await AssertProblemAsync(response, "server_error");
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private-password-marker", body);
        Assert.DoesNotContain("private-exception-marker", body);
        Assert.DoesNotContain("error@example.test", body);
        Assert.DoesNotContain("stackTrace", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(logs.Messages, message => message.Contains("API request failed.", StringComparison.Ordinal));
        Assert.False(logs.Messages.Any(message => message.Contains("private-password-marker", StringComparison.Ordinal)
            || message.Contains("private-exception-marker", StringComparison.Ordinal)), "Handled errors must not log input or raw exception details.");
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task KestrelRejectsOversizedBodyWithSafe413Problem()
    {
        using var limited = factory.WithWebHostBuilder(_ => { });
        limited.UseKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = 512;
            options.Listen(IPAddress.Loopback, 0);
        });
        using var client = limited.CreateClient();
        using var content = new StringContent("{\"displayName\":\"" + new string('x', 1024) + "\"}", Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/auth/register", content);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        await AssertProblemAsync(response, "payload_too_large");
        Assert.DoesNotContain(new string('x', 50), await response.Content.ReadAsStringAsync());
    }

    private sealed class BrokenRegistration : IUserRegistration
    {
        public Task<RegisterResult> CreateLearnerAsync(string email, string password, string displayName, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("private-exception-marker");
    }
}
