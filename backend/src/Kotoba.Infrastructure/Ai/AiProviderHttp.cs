using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kotoba.Application.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Kotoba.Infrastructure.Ai;

// Shared HTTP plumbing for every AI provider. Nothing here logs or surfaces the API key,
// the Authorization header, the request body or the response body: only the provider name,
// the model name, the HTTP status code and the latency are ever written to a log.
internal static class AiProviderHttp
{
    public const string ClientName = "kotoba-ai";
    public const int TimeoutSeconds = 45;
    public const int MaxEmbeddingInputs = 64;

    public static AiProviderException Fail(string code) => new(code);

    public static string? Setting(IConfiguration configuration, string key) =>
        configuration[key] is { } value && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    // Keeps the model out of the URL path unless it is a plain provider model name.
    public static string ModelName(string? model, string fallback)
    {
        var name = string.IsNullOrWhiteSpace(model) ? fallback : model.Trim();
        if (name.Length is 0 or > 120 || name.Contains("..", StringComparison.Ordinal)) throw Fail("ai.provider_error");
        foreach (var ch in name)
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not ('.' or '-' or '_' or ':' or '@')) throw Fail("ai.provider_error");
        return name;
    }

    public static Uri Endpoint(string baseUrl, string path)
    {
        if (!Uri.TryCreate(baseUrl.TrimEnd('/') + path, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw Fail("ai.provider_error");
        return uri;
    }

    public static HttpContent Body(JsonObject payload) => new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");

    public static JsonObject Part(string text) => new() { ["parts"] = new JsonArray(new JsonObject { ["text"] = text }) };

    public static async Task<(JsonElement Body, int LatencyMs)> SendAsync(HttpClient client, HttpRequestMessage request,
        string provider, string model, ILogger logger, string connectionCode, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        HttpResponseMessage response;
        try { response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Fail("ai.timeout"); }
        catch (HttpRequestException) { throw Fail(connectionCode); }
        using (response)
        {
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                Log(logger, provider, model, status, (int)watch.ElapsedMilliseconds);
                throw Fail(status switch { 401 or 403 => "ai.key_invalid", 429 => "ai.quota", _ => "ai.provider_error" });
            }
            JsonElement body;
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                if (document.RootElement.ValueKind != JsonValueKind.Object) throw Fail("ai.provider_error");
                body = document.RootElement.Clone();
            }
            catch (JsonException) { throw Fail("ai.provider_error"); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Fail("ai.timeout"); }
            catch (HttpRequestException) { throw Fail("ai.provider_error"); }
            var latency = (int)Math.Min(watch.ElapsedMilliseconds, int.MaxValue);
            Log(logger, provider, model, status, latency);
            return (body, latency);
        }
    }

    private static void Log(ILogger logger, string provider, string model, int status, int latencyMs) =>
        logger.LogInformation("AI provider {Provider} model {Model} returned {Status} in {LatencyMs} ms", provider, model, status, latencyMs);

    public static string? Text(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    public static int? Number(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    public static JsonElement? Child(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    public static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];

    public static JsonElement? First(JsonElement parent, string name)
    {
        foreach (var item in Items(parent, name)) return item;
        return null;
    }

    public static float[] Vector(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
            throw Fail("ai.provider_error");
        var vector = new float[value.GetArrayLength()];
        var index = 0;
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetSingle(out var number) || !float.IsFinite(number)) throw Fail("ai.provider_error");
            vector[index++] = number;
        }
        if (vector.Length == 0) throw Fail("ai.provider_error");
        return vector;
    }
}
