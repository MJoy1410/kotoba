namespace Kotoba.Application.Authentication.Shared;

public sealed record AuthUserResponse(Guid Id, string Email, string DisplayName, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);
