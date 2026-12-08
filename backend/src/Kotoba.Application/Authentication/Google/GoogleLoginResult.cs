using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Application.Authentication.Google;

public enum GoogleLoginStatus { SignedIn, Linked, AccountLinkRequired, LinkConflict, InvalidAccount, InvalidExternal }

// Avoid generated ToString() exposing the nested session response.
public sealed class GoogleLoginResult(GoogleLoginStatus status, SessionResult? session = null)
{
    public GoogleLoginStatus Status { get; } = status;
    public SessionResult? Session { get; } = session;
}
