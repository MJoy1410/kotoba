namespace Kotoba.Application.Authentication.Shared;

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, AuthUserResponse User);
