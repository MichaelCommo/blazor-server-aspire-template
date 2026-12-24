using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Project.Data;
using Project.Web.Status;
using Project.Worker;

namespace Project.Tests;

public sealed class ExampleJobTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task RunningAgainUpdatesTheSameRow()
    {
        using var job = new ExampleJob(_database, _time, NullLogger<ExampleJob>.Instance);

        await job.RunOnceAsync(CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(5));
        await job.RunOnceAsync(CancellationToken.None);

        var run = Assert.Single(await new JobRunQueries(_database).ListAsync());
        Assert.Equal(ExampleJob.Name, run.Name);
        Assert.Equal(_time.GetUtcNow(), run.LastRanAt);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(TaskCanceledException))] // What HttpClient throws when a request times out.
    public async Task ARunThatFailsIsTriedAgain(Type failure)
    {
        var contexts = new WorksOnlyTheSecondTime(_database, failure);
        using var job = new ExampleJob(contexts, _time, NullLogger<ExampleJob>.Instance);

        await job.StartAsync(CancellationToken.None);
        await contexts.WaitForCallAsync(1);
        _time.Advance(ExampleJob.Interval);
        await contexts.WaitForCallAsync(2);
        _time.Advance(ExampleJob.Interval);
        await contexts.WaitForCallAsync(3);
        await job.StopAsync(CancellationToken.None);

        Assert.Single(await new JobRunQueries(_database).ListAsync());
    }

    /// <summary>Runs happen one after another, so a third call means the second has finished with the shared connection.</summary>
    private sealed class WorksOnlyTheSecondTime(TestDatabase database, Type failure) : IDbContextFactory<AppDbContext>
    {
        private readonly TaskCompletionSource[] _calls = [.. Enumerable.Range(0, 3).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously))];
        private int _count;

        public Task WaitForCallAsync(int number) => _calls[number - 1].Task.WaitAsync(TimeSpan.FromSeconds(10));

        public AppDbContext CreateDbContext()
        {
            var number = ++_count;
            if (number <= _calls.Length)
            {
                _calls[number - 1].SetResult();
            }

            return number == 2 ? database.CreateDbContext() : throw (Exception)Activator.CreateInstance(failure)!;
        }
    }
}
