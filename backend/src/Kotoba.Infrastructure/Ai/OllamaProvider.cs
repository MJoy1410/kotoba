using System.Text.Json;
using System.Text.Json.Nodes;
using Kotoba.Application.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kotoba.Infrastructure.Ai;

// Ollama runs on the learner's own machine, so there is no API key and no cost. A connection
// failure means "Ollama is not running", which is ai.not_configured rather than a provider fault.
public sealed class OllamaCompletionProvider(IHttpClientFactory factory, IConfiguration configuration,
    IHostEnvironment environment, ILogger<OllamaCompletionProvider> logger) : IAiCompletionProvider
{
    public const string DefaultBaseUrl = "http://127.0.0.1:11434";
    private static readonly string[] Models = ["qwen2.5:7b", "llama3.1:8b", "gemma2:9b"];

    private readonly string baseUrl = AiProviderHttp.Setting(configuration, "Ai:Ollama:BaseUrl") ?? DefaultBaseUrl;
    private readonly string model = AiProviderHttp.Setting(configuration, "Ai:Ollama:Model") ?? Models[0];
    // Never probed over the network: a property getter must not do I/O.
    private readonly bool enabled = configuration.GetValue<bool?>("Ai:Ollama:Enabled") ?? environment.IsDevelopment();

    public string Provider => "Ollama";
    public bool RequiresKey => false;
    public string DefaultModel => model;
    public string[] SuggestedModels => Models;
    public bool ServerConfigured => enabled;

    public async Task<AiCompletion> CompleteAsync(AiPrompt prompt, AiCredential credential, CancellationToken ct)
    {
        var name = AiProviderHttp.ModelName(credential.Model, model);
        var root = string.IsNullOrWhiteSpace(credential.BaseUrl) ? baseUrl : credential.BaseUrl.Trim();
        var messages = new JsonArray();
        foreach (var message in prompt.Messages)
            messages.Add(new JsonObject { ["role"] = OllamaRequest.Role(message.Role), ["content"] = message.Content });
        if (messages.Count == 0) throw AiProviderHttp.Fail("ai.provider_error");
        var payload = new JsonObject
        {
            ["model"] = name,
            ["messages"] = messages,
            ["stream"] = false,
            ["options"] = new JsonObject { ["num_predict"] = prompt.MaxOutputTokens, ["temperature"] = prompt.Temperature },
        };
        if (prompt.Json) payload["format"] = "json";

        using var request = new HttpRequestMessage(HttpMethod.Post, AiProviderHttp.Endpoint(root, "/api/chat")) { Content = AiProviderHttp.Body(payload) };
        var (body, latencyMs) = await AiProviderHttp.SendAsync(factory.CreateClient(AiProviderHttp.ClientName), request,
            Provider, name, logger, "ai.not_configured", ct);
        var text = AiProviderHttp.Child(body, "message") is { } envelope ? AiProviderHttp.Text(envelope, "content") : null;
        if (string.IsNullOrWhiteSpace(text)) throw AiProviderHttp.Fail("ai.provider_error");
        return new(text, name, AiProviderHttp.Number(body, "prompt_eval_count"), AiProviderHttp.Number(body, "eval_count"), latencyMs);
    }
}

// Local embeddings for the RAG knowledge base.
public sealed class OllamaEmbeddingProvider(IHttpClientFactory factory, IConfiguration configuration, ILogger<OllamaEmbeddingProvider> logger)
    : IAiEmbeddingProvider
{
    private readonly string baseUrl = AiProviderHttp.Setting(configuration, "Ai:Ollama:BaseUrl") ?? OllamaCompletionProvider.DefaultBaseUrl;
    private readonly string model = AiProviderHttp.Setting(configuration, "Ai:Ollama:EmbeddingModel") ?? "nomic-embed-text";

    public string Provider => "Ollama";
    public string Model => model;

    public async Task<float[][]> EmbedAsync(IReadOnlyList<string> inputs, AiCredential credential, CancellationToken ct)
    {
        var name = AiProviderHttp.ModelName(model, model);
        var root = string.IsNullOrWhiteSpace(credential.BaseUrl) ? baseUrl : credential.BaseUrl.Trim();
        var count = Math.Min(inputs.Count, AiProviderHttp.MaxEmbeddingInputs);
        var vectors = new float[count][];
        var client = factory.CreateClient(AiProviderHttp.ClientName);
        for (var index = 0; index < count; index++)
        {
            var payload = new JsonObject { ["model"] = name, ["prompt"] = inputs[index] };
            using var request = new HttpRequestMessage(HttpMethod.Post, AiProviderHttp.Endpoint(root, "/api/embeddings")) { Content = AiProviderHttp.Body(payload) };
            var (body, _) = await AiProviderHttp.SendAsync(client, request, Provider, name, logger, "ai.not_configured", ct);
            vectors[index] = AiProviderHttp.Vector(body, "embedding");
        }
        return vectors;
    }
}

internal static class OllamaRequest
{
    public static string Role(string role) =>
        string.Equals(role, "system", StringComparison.OrdinalIgnoreCase) ? "system"
            : string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user";
}
