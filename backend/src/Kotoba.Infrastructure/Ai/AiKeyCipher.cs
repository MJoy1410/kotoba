using System.Security.Cryptography;
using System.Text;
using Kotoba.Application.Ai;
using Microsoft.Extensions.Configuration;

namespace Kotoba.Infrastructure.Ai;

// AES-GCM protection for the provider API keys the learner pastes in the UI.
// The master key only ever comes from User Secrets or the environment; it is never read from
// a committed file and never logged. Plain key material never leaves Protect/Unprotect.
public sealed class AiKeyCipher : IAiKeyCipher
{
    public const string MasterKeySetting = "Ai:KeyProtection:MasterKeyBase64";
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    // Associated data binds a ciphertext to this purpose and to the owning account, so a stored row
    // can be replayed neither into another feature nor into a different user's row.
    private static readonly byte[] Context = "kotoba.ai.provider_key.v1"u8.ToArray();

    private readonly byte[]? master;

    public AiKeyCipher(IConfiguration configuration) => master = Master(configuration[MasterKeySetting]);

    public bool Enabled => master is not null;

    public (string CipherText, string Nonce, string Tag, string Fingerprint, string Hint) Protect(string apiKey, Guid userId)
    {
        var key = master ?? throw new AiProviderException("ai.key_storage_unavailable");
        var plain = Encoding.UTF8.GetBytes(apiKey);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipherText = new byte[plain.Length];
        var tag = new byte[TagSize];
        using (var aes = new AesGcm(key, TagSize))
            aes.Encrypt(nonce, plain, cipherText, tag, AssociatedData(userId));
        CryptographicOperations.ZeroMemory(plain);
        return (Convert.ToBase64String(cipherText), Convert.ToBase64String(nonce), Convert.ToBase64String(tag), Fingerprint(apiKey), Hint(apiKey));
    }

    public string Unprotect(string cipherText, string nonce, string tag, Guid userId)
    {
        var key = master ?? throw new AiProviderException("ai.key_storage_unavailable");
        byte[] cipherBytes, nonceBytes, tagBytes;
        try
        {
            cipherBytes = Convert.FromBase64String(cipherText);
            nonceBytes = Convert.FromBase64String(nonce);
            tagBytes = Convert.FromBase64String(tag);
        }
        // A malformed row is indistinguishable from a tampered one for the caller.
        catch (FormatException) { throw new AiProviderException("ai.key_invalid"); }
        if (nonceBytes.Length != NonceSize || tagBytes.Length != TagSize) throw new AiProviderException("ai.key_invalid");
        var plain = new byte[cipherBytes.Length];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonceBytes, cipherBytes, tagBytes, plain, AssociatedData(userId));
            return Encoding.UTF8.GetString(plain);
        }
        // Never surface the crypto detail: a wrong or rotated master key and a tampered row look the same.
        catch (CryptographicException) { throw new AiProviderException("ai.key_invalid"); }
        catch (ArgumentException) { throw new AiProviderException("ai.key_invalid"); }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    private static byte[] AssociatedData(Guid userId)
    {
        var data = new byte[Context.Length + 16];
        Context.CopyTo(data, 0);
        _ = userId.TryWriteBytes(data.AsSpan(Context.Length));
        return data;
    }

    private static string Fingerprint(string apiKey) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey))).ToLowerInvariant();

    private static string Hint(string apiKey) => apiKey.Length <= 4 ? apiKey : apiKey[^4..];

    private static byte[]? Master(string? setting)
    {
        if (string.IsNullOrWhiteSpace(setting)) return null;
        Span<byte> buffer = stackalloc byte[KeySize + 1];
        if (!Convert.TryFromBase64String(setting.Trim(), buffer, out var written) || written != KeySize) return null;
        return buffer[..KeySize].ToArray();
    }
}
