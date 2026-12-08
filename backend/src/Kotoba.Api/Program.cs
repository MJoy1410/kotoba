using Kotoba.Api.Configuration;
using Kotoba.Api.Endpoints.Authentication;
using Kotoba.Infrastructure;
using Kotoba.Application;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddKotobaAuthentication();
builder.Services.AddKotobaGoogleAuthentication();
builder.Services.AddKotobaAuthorization();
builder.Services.AddKotobaErrorHandling();
builder.Services.AddKotobaWeb();

await using var app = builder.Build();

if (await app.SeedIdentityIfRequestedAsync())
{
    return;
}

app.UseExceptionHandler();
app.UseKotobaAuthResponseHeaders();
app.UseRouting();
app.UseKotobaBindingErrors();
app.UseCors(WebConfiguration.CorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => "Hello World!");
app.MapAuthEndpoints();

app.Run();

public partial class Program
{
}
