using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Kotoba.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Kotoba.Application.Authorization;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Kotoba")
    ?? throw new InvalidOperationException("Connection string 'Kotoba' is missing.");

builder.Services.AddDbContext<KotobaDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddUserStore<KotobaUserStore>()
    .AddRoleStore<RoleStore<IdentityRole<Guid>, KotobaDbContext, Guid>>()
    .AddClaimsPrincipalFactory<KotobaClaimsPrincipalFactory>();

builder.Services.AddScoped<RoleSessionInvalidator>();
builder.Services.AddScoped<IdentitySeeder>();

builder.Services.AddAuthorization(options =>
{
    foreach (var permission in Permissions.All)
    {
        options.AddPolicy(permission, policy =>
        {
            policy.RequireAuthenticatedUser();
            policy.RequireClaim(Permissions.ClaimType, permission);
        });
    }
});

await using var app = builder.Build();

if (app.Configuration.GetValue<bool>("SeedIdentity"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Identity seeding is only enabled in Development.");
    }

    await using var scope = app.Services.CreateAsyncScope();

    var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();

    await seeder.SeedAsync();

    app.Logger.LogInformation("Identity seed completed.");

    return;
}

app.MapGet("/", () => "Hello World!");

app.Run();
public partial class Program
{
}