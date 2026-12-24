using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Project.Tests;

public sealed class SeedUserTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task AListedUserIsCreatedOnceAsAnAdmin()
    {
        await using (await TestApp.StartAsync(_database, TestApp.OneUser)) { }
        await using (await TestApp.StartAsync(_database, TestApp.OneUser)) { }

        using var db = _database.CreateDbContext();
        var user = Assert.Single(db.Users);
        Assert.Equal(TestApp.Email, user.Email);
        Assert.Equal(user.Id, Assert.Single(db.UserRoles).UserId);
    }

    [Fact]
    public async Task ARemovedDefaultAccountStaysRemoved()
    {
        (string, string)[] two = [.. TestApp.OneUser, ("SeedUsers:1:Email", "second@example.test"), ("SeedUsers:1:Password", TestApp.Password)];
        await using (await TestApp.StartAsync(_database, two)) { }
        using (var db = _database.CreateDbContext())
        {
            Assert.Equal(1, await db.Users.Where(user => user.Email == "second@example.test").ExecuteDeleteAsync());
        }

        await using (await TestApp.StartAsync(_database, two)) { }

        using var after = _database.CreateDbContext();
        Assert.Equal(TestApp.Email, Assert.Single(after.Users).Email);
    }

    [Fact]
    public async Task ARefusedEntryCreatesNobodySoTheCorrectedListIsStillRead()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => TestApp.StartAsync(
            _database, [.. TestApp.OneUser, ("SeedUsers:1:Email", "second@example.test"), ("SeedUsers:1:Password", "short")]));

        using var db = _database.CreateDbContext();
        Assert.Empty(db.Users);
    }

    [Fact]
    public async Task ChangingTheConfiguredPasswordLeavesTheAccountAlone()
    {
        await using (await TestApp.StartAsync(_database, TestApp.OneUser)) { }

        await using var app = await TestApp.StartAsync(
            _database, ("SeedUsers:0:Email", TestApp.Email), ("SeedUsers:0:Password", "another-password-B"));
        var response = await TestApp.SignInAsync(app.NewBrowser(), TestApp.Email, TestApp.Password);

        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task WithNobodyListedTheAppStillStarts()
    {
        await using var app = await TestApp.StartAsync(_database);

        using var db = _database.CreateDbContext();
        Assert.Empty(db.Users);
    }

    [Theory]
    [InlineData("Email", TestApp.Email)]
    [InlineData("Password", TestApp.Password)]
    [InlineData("Password", "short", "Email", TestApp.Email)]
    [InlineData("Password", TestApp.Password, "Email", "someone@example.test ")]
    public async Task AnUnusableEntryStopsTheBootByNameNotValue(params string[] entry)
    {
        var settings = entry.Chunk(2).Select(pair => ($"SeedUsers:0:{pair[0]}", pair[1])).ToArray();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => TestApp.StartAsync(_database, settings));

        Assert.Contains("SeedUsers:0", error.Message);
        Assert.All(entry.Chunk(2), pair => Assert.DoesNotContain(pair[1], error.Message));
    }

    [Fact]
    public void TheShippedConfigCarriesNoAccounts()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.web.json"));

        Assert.False(JsonDocument.Parse(json).RootElement.TryGetProperty("SeedUsers", out _));
    }
}
