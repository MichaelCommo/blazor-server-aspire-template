using Microsoft.EntityFrameworkCore;
using Project.Data;
using Project.Data.Jobs;

namespace Project.Web.Status;

public sealed class JobRunQueries(IDbContextFactory<AppDbContext> contextFactory)
{
    public async Task<List<JobRun>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.JobRuns.AsNoTracking().OrderBy(run => run.Name).ToListAsync(cancellationToken);
    }
}
