using System.Security.Claims;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Identity;

public class KotobaUserStore : UserStore<ApplicationUser, IdentityRole<Guid>, KotobaDbContext, Guid>
{
    private const string UnsupportedMessage =
        "Kotoba does not support persisted user claims. Assign permissions through role claims.";

    public KotobaUserStore(KotobaDbContext context, IdentityErrorDescriber? describer = null) : base(context, describer)
    {
    }

    public override Task<IList<Claim>> GetClaimsAsync(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(UnsupportedMessage);
    }

    public override Task AddClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(UnsupportedMessage);
    }

    public override Task ReplaceClaimAsync(ApplicationUser user, Claim claim, Claim newClaim, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(UnsupportedMessage);
    }

    public override Task RemoveClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(UnsupportedMessage);
    }

    public override Task<IList<ApplicationUser>> GetUsersForClaimAsync(Claim claim, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException(UnsupportedMessage);
    }
}