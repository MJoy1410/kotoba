using Kotoba.Application.Authentication.Shared;

namespace Kotoba.Application.Authentication.Interfaces;

public interface IAuthenticationSessions
{
    Task<SessionResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
    Task<SessionResult> RefreshAsync(string? token, CancellationToken cancellationToken = default);
    Task LogoutAsync(string? token, CancellationToken cancellationToken = default);
}
