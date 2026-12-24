using Microsoft.EntityFrameworkCore;
using Project.Data;
using Project.Data.Jobs;

namespace Project.Worker;

/// <summary>Stands in for real work: every ten seconds it records that it ran, which the home page shows.</summary>
public sealed class ExampleJob(
    IDbContextFactory<AppDbContext> contexts,
    TimeProvider time,
    ILogger<ExampleJob> logger) : BackgroundService
{
    public const string Name = "example";

    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Left uncaught, one failure would stop the whole worker. The next turn tries again.
                // Asks whether the worker is stopping, not what was thrown: a web request that times out also throws as canceled.
                logger.LogError(exception, "The {Job} job failed.", Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);

        var run = await db.JobRuns.FindAsync([Name], cancellationToken);
        if (run is null)
        {
            run = new JobRun { Name = Name };
            db.JobRuns.Add(run);
        }

        run.LastRanAt = time.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }
}
