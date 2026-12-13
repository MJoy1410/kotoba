using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kotoba.Application.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Kotoba.Infrastructure.Ai;

// Google Gemini over the public generative language API. The learner's own key is sent in the
// x-goog-api-key header rather than the query string so it cannot leak into logs or proxies.
public sealed class GeminiCompletionProvider(IHttpClientFactory factory, IConfiguration configuration, ILogger<GeminiCompletionProvider> logger)
    : IAiCompletionProvider
{
    public const string DefaultBaseUrl = "https://generativelanguage.googleapis.com";
    private static readonly string[] Models = ["gemini-2.5-flash", "gemini-2.5-pro", "gemini-2.0-flash"];

    private readonly string? serverKey = AiProviderHttp.Setting(configuration, "Ai:Gemini:ApiKey");
    private readonly string baseUrl = AiProviderHttp.Setting(configuration, "Ai:Gemini:BaseUrl") ?? DefaultBaseUrl;
    private readonly string model = AiProviderHttp.Setting(configuration, "Ai:Gemini:Model") ?? Models[0];

    public string Provider => "Gemini";
    public bool RequiresKey => true;
    public string DefaultModel => model;
    public string[] SuggestedModels => Models;
    public bool ServerConfigured => serverKey is not null;

    public async Task<AiCompletion> CompleteAsync(AiPrompt prompt, AiCredential credential, CancellationToken ct)
    {
        var key = GeminiRequest.Key(credential, serverKey);
        var name = GeminiRequest.Model(credential.Model, model);
        var contents = new JsonArray();
        var system = new StringBuilder();
        foreach (var message in prompt.Messages)
        {
            if (string.Equals(message.Role, "system", StringComparison.OrdinalIgnoreCase))
            {
                if (system.Length > 0) system.Append('\n');
                system.Append(message.Content);
                continue;
            }
            var role = string.Equals(message.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
            contents.Add(new JsonObject { ["role"] = role, ["parts"] = new JsonArray(new JsonObject { ["text"] = message.Content }) });
        }
        if (contents.Count == 0) throw AiProviderHttp.Fail("ai.provider_error");
        var generation = new JsonObject { ["temperature"] = prompt.Temperature, ["maxOutputTokens"] = prompt.MaxOutputTokens };
        if (prompt.Json) generation["responseMimeType"] = "application/json";
        var payload = new JsonObject { ["contents"] = contents, ["generationConfig"] = generation };
        if (system.Length > 0) payload["systemInstruction"] = AiProviderHttp.Part(system.ToString());

        using var request = new HttpRequestMessage(HttpMethod.Post, AiProviderHttp.Endpoint(baseUrl, $"/v1beta/models/{name}:generateContent"));
        request.Headers.Add(GeminiRequest.KeyHeader, key);
        request.Content = AiProviderHttp.Body(payload);
        var (body, latencyMs) = await AiProviderHttp.SendAsync(factory.CreateClient(AiProviderHttp.ClientName), request,
            Provider, name, logger, "ai.provider_error", ct);
        return Read(body, name, latencyMs);
    }

    private static AiCompletion Read(JsonElement body, string model, int latencyMs)
    {
        // A safety block or a candidate that produced no text is a provider failure, never a usable answer.
        if (AiProviderHttp.Child(body, "promptFeedback") is { } feedback && AiProviderHttp.Text(feedback, "blockReason") is not null)
            throw AiProviderHttp.Fail("ai.provider_error");
        var text = new StringBuilder();
        if (AiProviderHttp.First(body, "candidates") is { } candidate && AiProviderHttp.Child(candidate, "content") is { } content)
            foreach (var part in AiProviderHttp.Items(content, "parts"))
                if (AiProviderHttp.Text(part, "text") is { Length: > 0 } value) text.Append(value);
        if (text.Length == 0) throw AiProviderHttp.Fail("ai.provider_error");
        var usage = AiProviderHttp.Child(body, "usageMetadata");
        return new(text.ToString(), model,
            usage is null ? null : AiProviderHttp.Number(usage.Value, "promptTokenCount"),
            usage is null ? null : AiProviderHttp.Number(usage.Value, "candidatesTokenCount"),
            latencyMs);
    }
}

// Gemini text embeddings for the RAG knowledge base.
public sealed class GeminiEmbeddingProvider(IHttpClientFactory factory, IConfiguration configuration, ILogger<GeminiEmbeddingProvider> logger)
    : IAiEmbeddingProvider
{
    private readonly string? serverKey = AiProviderHttp.Setting(configuration, "Ai:Gemini:ApiKey");
    private readonly string baseUrl = AiProviderHttp.Setting(configuration, "Ai:Gemini:BaseUrl") ?? GeminiCompletionProvider.DefaultBaseUrl;
    private readonly string model = AiProviderHttp.Setting(configuration, "Ai:Gemini:EmbeddingModel") ?? "text-embedding-004";

    public string Provider => "Gemini";
    public string Model => model;

    public async Task<float[][]> EmbedAsync(IReadOnlyList<string> inputs, AiCredential credential, CancellationToken ct)
    {
        var key = GeminiRequest.Key(credential, serverKey);
        var name = GeminiRequest.Model(model, model);
        var count = Math.Min(inputs.Count, AiProviderHttp.MaxEmbeddingInputs);
        var vectors = new float[count][];
        var client = factory.CreateClient(AiProviderHttp.ClientName);
        for (var index = 0; index < count; index++)
        {
            var payload = new JsonObject { ["model"] = $"models/{name}", ["content"] = AiProviderHttp.Part(inputs[index]) };
            using var request = new HttpRequestMessage(HttpMethod.Post, AiProviderHttp.Endpoint(baseUrl, $"/v1beta/models/{name}:embedContent"));
            request.Headers.Add(GeminiRequest.KeyHeader, key);
            request.Content = AiProviderHttp.Body(payload);
            var (body, _) = await AiProviderHttp.SendAsync(client, request, Provider, name, logger, "ai.provider_error", ct);
            var embedding = AiProviderHttp.Child(body, "embedding") ?? throw AiProviderHttp.Fail("ai.provider_error");
            vectors[index] = AiProviderHttp.Vector(embedding, "values");
        }
        return vectors;
    }
}

internal static class GeminiRequest
{
    public const string KeyHeader = "x-goog-api-key";

    public static string Key(AiCredential credential, string? serverKey)
    {
        var key = string.IsNullOrWhiteSpace(credential.ApiKey) ? serverKey : credential.ApiKey.Trim();
        return string.IsNullOrEmpty(key) ? throw AiProviderHttp.Fail("ai.not_configured") : key;
    }

    // Accept the "models/<name>" form the Google docs use, then validate the bare model name.
    public static string Model(string? model, string fallback)
    {
        var name = model?.Trim();
        if (name is not null && name.StartsWith("models/", StringComparison.OrdinalIgnoreCase)) name = name["models/".Length..];
        return AiProviderHttp.ModelName(name, fallback);
    }
}
