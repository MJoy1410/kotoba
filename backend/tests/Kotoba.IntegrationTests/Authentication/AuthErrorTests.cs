using System.Net;
using System.Text;
using System.Text.Json;
using Kotoba.Application.Authentication.Interfaces;
using Kotoba.Application.Authentication.Register;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
        using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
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
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
    }

    private sealed class BrokenRegistration : IUserRegistration
    {
        public Task<RegisterResult> CreateLearnerAsync(string email, string password, string displayName, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("private-exception-marker");
    }
}
