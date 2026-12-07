using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Kotoba")
    ?? throw new InvalidOperationException("Connection string 'Kotoba' is missing.");

builder.Services.AddDbContext<KotobaDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

var app = builder.Build();

app.MapGet("/", () => "Hello World!");

app.Run();