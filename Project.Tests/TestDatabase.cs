using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Project.Data;

namespace Project.Tests;

/// <summary>SQLite rather than the EF in-memory provider, so keys and constraints are enforced.</summary>
public sealed class TestDatabase : IDbContextFactory<AppDbContext>, IDisposable
{
    // One shared connection: an in-memory database lives only as long as its connection.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<AppDbContext> _options;

    public TestDatabase()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;

        using var db = CreateDbContext();
        db.Database.EnsureCreated();
    }

    public SqliteConnection Connection => _connection;

    public AppDbContext CreateDbContext() => new(_options);

    /// <summary>Every query fails afterwards: the next one opens a new in-memory database, which has no tables.</summary>
    public void GoDown() => _connection.Close();

    public void Dispose() => _connection.Dispose();
}
