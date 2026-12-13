using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Kotoba.Application.Ai;
using Microsoft.Extensions.Logging;

namespace Kotoba.Infrastructure.Ai;

// Any OpenAI-compatible endpoint (OpenAI, DeepSeek, Groq, a self-hosted gateway). Both the key
// and the base URL always come from the learner's own credential, so this provider is never
// server configured and never has a default base URL.
public sealed class OpenAiCompatibleProvider(IHttpClientFactory factory, ILogger<OpenAiCompatibleProvider> logger) : IAiCompletionProvider
{
    private static readonly string[] Models = ["gpt-4o-mini", "gpt-4o", "deepseek-chat"];

    public string Provider => "OpenAiCompatible";
    public bool RequiresKey => true;
    // Only a label for the key form: the credential's own model always wins.
    public string DefaultModel => Models[0];
    public string[] SuggestedModels => Models;
    public bool ServerConfigured => false;

    public async Task<AiCompletion> CompleteAsync(AiPrompt prompt, AiCredential credential, CancellationToken ct)
    {
        var apiKey = credential.ApiKey?.Trim();
        var root = credential.BaseUrl?.Trim();
        if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(root)) throw AiProviderHttp.Fail("ai.not_configured");
        var name = AiProviderHttp.ModelName(credential.Model, DefaultModel);
        var messages = new JsonArray();
        foreach (var message in prompt.Messages)
            messages.Add(new JsonObject { ["role"] = Role(message.Role), ["content"] = message.Content });
        if (messages.Count == 0) throw AiProviderHttp.Fail("ai.provider_error");
        var payload = new JsonObject
        {
            ["model"] = name,
            ["messages"] = messages,
            ["stream"] = false,
            ["max_tokens"] = prompt.MaxOutputTokens,
            ["temperature"] = prompt.Temperature,
        };
        if (prompt.Json) payload["response_format"] = new JsonObject { ["type"] = "json_object" };

        using var request = new HttpRequestMessage(HttpMethod.Post, AiProviderHttp.Endpoint(root, "/chat/completions"))
        {
            Content = AiProviderHttp.Body(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        var (body, latencyMs) = await AiProviderHttp.SendAsync(factory.CreateClient(AiProviderHttp.ClientName), request,
            Provider, name, logger, "ai.provider_error", ct);
        var choice = AiProviderHttp.First(body, "choices") ?? throw AiProviderHttp.Fail("ai.provider_error");
        var text = AiProviderHttp.Child(choice, "message") is { } envelope ? AiProviderHttp.Text(envelope, "content") : null;
        if (string.IsNullOrWhiteSpace(text)) throw AiProviderHttp.Fail("ai.provider_error");
        var usage = AiProviderHttp.Child(body, "usage");
        return new(text, name, usage is null ? null : AiProviderHttp.Number(usage.Value, "prompt_tokens"),
            usage is null ? null : AiProviderHttp.Number(usage.Value, "completion_tokens"), latencyMs);
    }

    private static string Role(string role) =>
        string.Equals(role, "system", StringComparison.OrdinalIgnoreCase) ? "system"
            : string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user";
}
