namespace Kotoba.Application.Accounts.Admin;

public sealed record ManagedAccount(Guid Id, string Email, string DisplayName, string[] Roles, bool IsActive,
    DateTimeOffset? LockoutEnd, DateTime CreatedAt, DateTime UpdatedAt, string Version);
public sealed record AccountPage(ManagedAccount[] Items, int Page, int PageSize, int Total);
public sealed record ChangeRolesRequest(string[]? Roles, string? Version);
public sealed record ChangeAccountStatusRequest(bool? IsActive, string? Version);
public sealed record AccountActor(Guid Id, string Stamp, Guid FamilyId);
public enum AccountChangeStatus { Succeeded, InvalidSession, Forbidden, NotFound, Changed, LastAdmin, ValidationFailed }
public sealed record AccountChangeResult(AccountChangeStatus Status, ManagedAccount? Account = null);

public interface IAccountAdministration
{
    Task<AccountPage> ListAsync(int page, int pageSize, string query, CancellationToken cancellationToken);
    Task<AccountChangeResult> ChangeRolesAsync(AccountActor actor, Guid id, ChangeRolesRequest request, CancellationToken cancellationToken);
    Task<AccountChangeResult> ChangeStatusAsync(AccountActor actor, Guid id, ChangeAccountStatusRequest request, CancellationToken cancellationToken);
}
