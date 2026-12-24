using Project.Web.Status;

namespace Project.Tests;

public class DatabaseStatusQueriesTests
{
    [Fact]
    public async Task AReachableDatabaseSaysSo()
    {
        using var db = new TestDatabase();

        var status = await new DatabaseStatusQueries(db).GetAsync();

        Assert.True(status.Reachable);
        Assert.Equal(0, status.AppliedMigrations);
    }
}
