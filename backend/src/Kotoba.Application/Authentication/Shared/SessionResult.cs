using System.Text.Json.Serialization;

namespace Kotoba.Application.Authentication.Shared;

public enum SessionStatus { Succeeded, InvalidCredentials, InvalidSession, ValidationFailed }

// A class deliberately avoids record.ToString() exposing the cookie secret.
public sealed class SessionResult
{
    private SessionResult(SessionStatus status) { Status = status; }

    public SessionStatus Status { get; }
    public AuthResponse? Response { get; private init; }
    [JsonIgnore] public string? RefreshToken { get; private init; }
    [JsonIgnore] public DateTime RefreshExpiresAt { get; private init; }
    public IReadOnlyDictionary<string, string[]> Errors { get; private init; } = new Dictionary<string, string[]>();

    public static SessionResult Success(AuthResponse response, string token, DateTime expiresAt) =>
        new(SessionStatus.Succeeded) { Response = response, RefreshToken = token, RefreshExpiresAt = expiresAt };
    public static SessionResult InvalidCredentials() => new(SessionStatus.InvalidCredentials);
    public static SessionResult InvalidSession() => new(SessionStatus.InvalidSession);
    public static SessionResult Invalid(IReadOnlyDictionary<string, string[]> errors) =>
        new(SessionStatus.ValidationFailed) { Errors = errors };
}
