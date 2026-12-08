using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Kotoba.IntegrationTests.Fixtures;

public sealed class RegistrationInsertInterceptor : SaveChangesInterceptor
{
    private readonly string _email;

    private readonly TaskCompletionSource<bool> _bothReady =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _insertArrivals;
    private int _uniqueViolations;

    public int InsertArrivals => Volatile.Read(ref _insertArrivals);

    public int UniqueViolations => Volatile.Read(ref _uniqueViolations);

    public RegistrationInsertInterceptor(string email)
    {
        _email = email;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not KotobaDbContext context)
        {
            return result;
        }

        var insertsTargetUser = context.ChangeTracker
            .Entries<ApplicationUser>()
            .Any(entry =>
                entry.State == EntityState.Added
                && string.Equals(
                    entry.Entity.Email,
                    _email,
                    StringComparison.OrdinalIgnoreCase));

        if (!insertsTargetUser)
        {
            return result;
        }

        Assert.NotNull(context.Database.CurrentTransaction);

        if (Interlocked.Increment(ref _insertArrivals) == 2)
        {
            _bothReady.TrySetResult(true);
        }

        await _bothReady.Task.WaitAsync(
            TimeSpan.FromSeconds(15),
            cancellationToken);

        return result;
    }

    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Exception is DbUpdateException
            {
                InnerException: PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    TableName: "users",
                    ConstraintName: "ux_users_normalized_email"
                }
            })
        {
            Interlocked.Increment(ref _uniqueViolations);
        }

        return Task.CompletedTask;
    }
}