namespace Kotoba.Api.Authentication;

// Local, single-process replay protection. Restarting the API intentionally cancels pending flows.
public sealed class GoogleFlowStore(TimeProvider clock)
{
    private readonly Dictionary<string, DateTimeOffset> flows = new(StringComparer.Ordinal);
    private readonly object gate = new();

    public string? Create()
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            foreach (var key in flows.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray()) flows.Remove(key);
            if (flows.Count >= 1024) return null;
            var id = Guid.NewGuid().ToString("N");
            flows.Add(id, now.AddMinutes(5));
            return id;
        }
    }

    public bool Consume(string? id)
    {
        lock (gate) return id is not null && flows.Remove(id, out var expiry) && expiry > clock.GetUtcNow();
    }
}
