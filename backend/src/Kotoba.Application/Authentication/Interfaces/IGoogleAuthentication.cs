using Kotoba.Application.Authentication.Google;

namespace Kotoba.Application.Authentication.Interfaces;

public interface IGoogleAuthentication
{
    Task<bool> VerifyLinkAsync(GoogleLinkContext account, string password, CancellationToken cancellationToken = default);
    Task<GoogleLoginResult> CompleteAsync(GoogleIdentity identity, GoogleLinkContext? account = null, CancellationToken cancellationToken = default);
}
