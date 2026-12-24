using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Project.Data.Accounts;
using Project.Web.Auth;

namespace Project.Tests;

public sealed class UsersPageTests : IDisposable
{
    private const string NewEmail = "new-person@example.test";
    private const string NewPassword = "a-temporary-password-T";

    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private Task<TestApp> StartAsync() => TestApp.StartAsync(_database, TestApp.OneUser);

    private static async Task<HttpClient> SignedInAsync(TestApp app, string email = TestApp.Email, string password = TestApp.Password)
    {
        var browser = app.NewBrowser();
        await TestApp.SignInAsync(browser, email, password);
        return browser;
    }

    private static async Task<HttpClient> AdminWhoAddedSomeoneAsync(TestApp app)
    {
        var admin = await SignedInAsync(app);
        await TestApp.AddUserAsync(admin, NewEmail, NewPassword);
        return admin;
    }

    private ApplicationUser? Find(string email)
    {
        using var db = _database.CreateDbContext();
        return db.Users.AsNoTracking().SingleOrDefault(user => user.Email == email);
    }

    private bool IsAdmin(string email)
    {
        using var db = _database.CreateDbContext();
        return db.UserRoles.Any(membership => membership.UserId == db.Users.Single(user => user.Email == email).Id);
    }

    private static void AssertNoAccess(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(AppAuthentication.NoAccessPath, response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task AnAdminAddsSomeoneWhoCanSignIn()
    {
        await using var app = await StartAsync();

        var response = await TestApp.AddUserAsync(await SignedInAsync(app), NewEmail, NewPassword);
        var person = await SignedInAsync(app, NewEmail, NewPassword);

        Assert.Contains($"Added {NewEmail}.", await response.Content.ReadAsStringAsync());
        Assert.Equal(NewEmail, await person.GetStringAsync(TestApp.UnmarkedPath));
    }

    [Theory]
    [InlineData("o'brien@example.test")]
    [InlineData("jos\u00e9@example.test")]
    [InlineData("first+tag@example.test")]
    public async Task AnUnusualButRealEmailCanBeAddedAndSignIn(string email)
    {
        await using var app = await StartAsync();

        await TestApp.AddUserAsync(await SignedInAsync(app), email, NewPassword);
        var person = await SignedInAsync(app, email, NewPassword);

        Assert.Equal(email, await person.GetStringAsync(TestApp.UnmarkedPath));
    }

    [Fact]
    public async Task SomeoneWhoWasAddedIsNotAnAdmin()
    {
        await using var app = await StartAsync();
        await AdminWhoAddedSomeoneAsync(app);
        var person = await SignedInAsync(app, NewEmail, NewPassword);

        AssertNoAccess(await person.GetAsync(AppAuthentication.UsersPath));
        AssertNoAccess(await TestApp.AddUserAsync(person, "sneaked-in@example.test", NewPassword));
        AssertNoAccess(await TestApp.ChangeUserAsync(person, "RemoveId", Find(TestApp.Email)!.Id));
        AssertNoAccess(await TestApp.ChangeUserAsync(person, "MakeAdminId", Find(NewEmail)!.Id));

        Assert.Null(Find("sneaked-in@example.test"));
        Assert.NotNull(Find(TestApp.Email));
        Assert.False(IsAdmin(NewEmail));
        Assert.Contains("have access to this page", await person.GetStringAsync(AppAuthentication.NoAccessPath));
    }

    [Fact]
    public async Task AnAdminCanBeMadeAndUnmade()
    {
        await using var app = await StartAsync();
        var admin = await AdminWhoAddedSomeoneAsync(app);
        var person = await SignedInAsync(app, NewEmail, NewPassword);
        var id = Find(NewEmail)!.Id;

        // Twice each, as from a page that was out of date.
        await TestApp.ChangeUserAsync(admin, "MakeAdminId", id);
        var made = await TestApp.ChangeUserAsync(admin, "MakeAdminId", id);
        Assert.Contains($"{NewEmail} is now an admin.", await made.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync(AppAuthentication.UsersPath)).StatusCode);

        await TestApp.ChangeUserAsync(admin, "RemoveAdminId", id);
        var unmade = await TestApp.ChangeUserAsync(admin, "RemoveAdminId", id);
        Assert.Contains($"{NewEmail} is no longer an admin.", await unmade.Content.ReadAsStringAsync());
        AssertNoAccess(await person.GetAsync(AppAuthentication.UsersPath));
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync(TestApp.UnmarkedPath)).StatusCode);
    }

    [Fact]
    public async Task AdminRightsComeFromTheDatabaseNotTheCookie()
    {
        await using var app = await StartAsync();
        await AdminWhoAddedSomeoneAsync(app);
        var authorization = app.Services.GetRequiredService<IAuthorizationService>();

        async Task<bool> IsAllowedAsync(string email, params Claim[] extra) => (await authorization.AuthorizeAsync(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Find(email)!.Id), .. extra], "cookie")),
            AppAuthentication.AdminPolicy)).Succeeded;

        Assert.True(await IsAllowedAsync(TestApp.Email));
        Assert.False(await IsAllowedAsync(NewEmail, new Claim(ClaimTypes.Role, AppAuthentication.AdminRole)));
    }

    [Fact]
    public async Task OnlyAdminsAreShownTheTab()
    {
        await using var app = await StartAsync();
        var admin = await AdminWhoAddedSomeoneAsync(app);
        var person = await SignedInAsync(app, NewEmail, NewPassword);

        Assert.Contains("href=\"/users\"", await admin.GetStringAsync("/"));
        Assert.DoesNotContain("href=\"/users\"", await person.GetStringAsync("/"));
    }

    [Theory]
    [InlineData("", NewPassword, "Enter their email.")]
    [InlineData("not an email", NewPassword, "That email doesn&#x27;t look right.")]
    [InlineData("two words@example.test", NewPassword, "is invalid.")]
    [InlineData(NewEmail, "", "Enter a temporary password.")]
    [InlineData(NewEmail, "all-lower-case", "at least one uppercase")]
    public async Task ARefusalSaysWhyAndAddsNobody(string email, string password, string expected)
    {
        await using var app = await StartAsync();

        var response = await TestApp.AddUserAsync(await SignedInAsync(app), email, password);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Contains(expected, page);
        Assert.True(password.Length == 0 || !page.Contains(password));
        using var db = _database.CreateDbContext();
        Assert.Single(db.Users);
    }

    [Fact]
    public async Task AnEmailCannotBeAddedTwice()
    {
        await using var app = await StartAsync();
        var admin = await AdminWhoAddedSomeoneAsync(app);

        var response = await TestApp.AddUserAsync(admin, NewEmail.ToUpperInvariant(), NewPassword);

        Assert.Contains("already has an account.", await response.Content.ReadAsStringAsync());
        using var db = _database.CreateDbContext();
        Assert.Equal(2, db.Users.Count());
    }

    [Fact]
    public async Task ARemovedPersonIsSignedOutAndCannotComeBack()
    {
        await using var app = await StartAsync();
        var admin = await AdminWhoAddedSomeoneAsync(app);
        var person = await SignedInAsync(app, NewEmail, NewPassword);
        var id = Find(NewEmail)!.Id;

        var response = await TestApp.ChangeUserAsync(admin, "RemoveId", id);

        Assert.Contains($"Removed {NewEmail}.", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await person.GetAsync(TestApp.UnmarkedPath)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await TestApp.SignInAsync(app.NewBrowser(), NewEmail, NewPassword)).StatusCode);

        // A second click on a page that still lists them.
        var again = await TestApp.ChangeUserAsync(admin, "RemoveId", id);
        Assert.Contains("already been removed", await again.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("RemoveId")]
    [InlineData("RemoveAdminId")]
    public async Task AnAdminCannotRemoveOrDemoteThemselvesSoOneAlwaysRemains(string button)
    {
        await using var app = await StartAsync();

        var response = await TestApp.ChangeUserAsync(await SignedInAsync(app), button, Find(TestApp.Email)!.Id);

        Assert.Contains("change your own account here.", await response.Content.ReadAsStringAsync());
        Assert.True(IsAdmin(TestApp.Email));
    }
}
