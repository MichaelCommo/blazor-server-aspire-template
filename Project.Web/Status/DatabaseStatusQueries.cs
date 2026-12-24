using Microsoft.EntityFrameworkCore;
using Project.Data;

namespace Project.Web.Status;

public sealed record DatabaseStatus(bool Reachable, int AppliedMigrations, int PendingMigrations);

public sealed class DatabaseStatusQueries(IDbContextFactory<AppDbContext> contextFactory)
{
    public async Task<DatabaseStatus> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        if (!await db.Database.CanConnectAsync(cancellationToken))
        {
            return new DatabaseStatus(Reachable: false, AppliedMigrations: 0, PendingMigrations: 0);
        }

        var applied = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
        var pending = await db.Database.GetPendingMigrationsAsync(cancellationToken);
        return new DatabaseStatus(Reachable: true, applied.Count(), pending.Count());
    }
}
