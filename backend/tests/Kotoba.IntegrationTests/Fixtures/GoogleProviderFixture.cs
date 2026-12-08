using System.Diagnostics;

namespace Kotoba.IntegrationTests.Fixtures;

public sealed class GoogleProviderFixture : IAsyncLifetime
{
    private Process? process;
    private Task<string>? errors;
    public string Url { get; private set; } = "";

    public static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))) directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
        }
    }

    public async Task InitializeAsync()
    {
        var start = new ProcessStartInfo("node")
        {
            WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add("postman/mocks/google-oauth/default.js");
        start.Environment["PORT"] = "0";
        process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start test OAuth provider.");
        errors = process.StandardError.ReadToEndAsync();
        var line = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15));
        Assert.StartsWith("Provider listening: ", line);
        Url = "http://127.0.0.1:" + int.Parse(line!["Provider listening: ".Length..]);
    }

    public async Task DisposeAsync()
    {
        if (process is null) return;
        if (!process.HasExited) process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync();
        if (errors is not null) _ = await errors;
        process.Dispose();
    }
}
