using System.Net;
using Kotoba.Application.Ai;
using Kotoba.Infrastructure.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.Infrastructure.Configuration;

public static class AiConfiguration
{
    public static IServiceCollection AddKotobaAi(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Ai");
        // Clamped so a bad setting cannot remove the daily limit or ask a provider for an absurd answer.
        var options = new AiOptions(
            Math.Clamp(section.GetValue("DailyRequestLimit", 60), 1, 1000),
            Math.Clamp(section.GetValue("SessionTurnLimit", 20), 1, 100),
            Math.Clamp(section.GetValue("HistoryTurns", 8), 1, 50),
            Math.Clamp(section.GetValue("MaxOutputTokens", 900), 128, 8000),
            Math.Clamp(section.GetValue("TimeoutSeconds", AiProviderHttp.TimeoutSeconds), 5, 120),
            AiProviderHttp.Setting(configuration, "Ai:DefaultProvider"));
        services.AddSingleton(options);

        services.AddHttpClient(AiProviderHttp.ClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });

        // The master key lives in User Secrets or the environment only; a missing key disables key storage.
        services.AddSingleton<IAiKeyCipher, AiKeyCipher>();

        services.AddSingleton<IAiCompletionProvider, GeminiCompletionProvider>();
        services.AddSingleton<IAiCompletionProvider, OllamaCompletionProvider>();
        services.AddSingleton<IAiCompletionProvider, OpenAiCompatibleProvider>();
        services.AddSingleton<IAiEmbeddingProvider, GeminiEmbeddingProvider>();
        services.AddSingleton<IAiEmbeddingProvider, OllamaEmbeddingProvider>();

        // One scoped store behind all four ports, so a single DbContext and one transaction serve a request.
        services.AddScoped<AiStore>();
        services.AddScoped<IAiKeyStore>(provider => provider.GetRequiredService<AiStore>());
        services.AddScoped<IAiSessionStore>(provider => provider.GetRequiredService<AiStore>());
        services.AddScoped<IAiKnowledgeStore>(provider => provider.GetRequiredService<AiStore>());
        services.AddScoped<IAiLessonContext>(provider => provider.GetRequiredService<AiStore>());

        // Admin-triggered knowledge ingestion: manual redirects (each hop is re-guarded),
        // decompression on, and a pinned connect callback that only dials validated public IPs.
        services.AddHttpClient(AiIngestionHttp.ClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("KotobaKnowledgeBot/1.0 (+admin-import)");
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            ConnectCallback = AiIngestionHttp.PinnedConnectCallback,
        });

        services.AddScoped<IWebKnowledgeFetcher, WebKnowledgeFetcher>();
        services.AddScoped<IYouTubeKnowledgeFetcher, YouTubeKnowledgeFetcher>();
        services.AddScoped<IResourceKnowledgeScanner, ResourceKnowledgeScanner>();

        return services;
    }
}
