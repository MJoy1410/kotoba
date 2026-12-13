using Kotoba.Api.Configuration;
using Kotoba.Infrastructure;
using Kotoba.Application;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddKotobaAuthentication();
builder.Services.AddKotobaGoogleAuthentication();
builder.Services.AddKotobaAuthorization();
builder.Services.AddKotobaErrorHandling();
builder.Services.AddKotobaControllers();
builder.Services.AddKotobaWeb();

await using var app = builder.Build();

if (await app.SeedIdentityIfRequestedAsync())
{
    return;
}

if (await app.BootstrapAdminIfRequestedAsync()) return;
if (await app.SeedJlptDataIfRequestedAsync()) return;

app.UseExceptionHandler();
app.UseKotobaAuthResponseHeaders();
app.UseRouting();
app.UseKotobaBindingErrors();
app.UseCors(WebConfiguration.CorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program
{
}
