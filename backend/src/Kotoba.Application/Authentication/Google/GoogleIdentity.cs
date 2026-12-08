namespace Kotoba.Application.Authentication.Google;

public sealed record GoogleIdentity(string Subject, string Email, string DisplayName, bool EmailVerified);

public sealed record GoogleLinkContext(Guid UserId, Guid FamilyId, string SecurityStamp);
