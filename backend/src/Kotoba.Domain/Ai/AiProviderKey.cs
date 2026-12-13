namespace Kotoba.Domain.Ai;

public sealed class AiProviderKey
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AiProvider Provider { get; set; }
    public string Label { get; set; } = "";
    public string CipherText { get; set; } = "";
    public string Nonce { get; set; } = "";
    public string Tag { get; set; } = "";
    // SHA-256 hex of the raw key; lets us detect duplicates without decrypting.
    public string Fingerprint { get; set; } = "";
    public string Hint { get; set; } = "";
    public string Model { get; set; } = "";
    public string? BaseUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
