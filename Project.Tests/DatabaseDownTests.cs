using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Project.Web.Auth;

namespace Project.Tests;

public sealed class DatabaseDownTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    /// <param name="recheckDue">Whether the next request re-checks the cookie against the account, which reads the database.</param>
    private async Task<(TestApp App, HttpClient Browser)> SignedInAsync(bool recheckDue)
    {
        var app = await TestApp.StartAsync(_database, TestApp.OneUser);
        var browser = app.NewBrowser();
        await TestApp.SignInAsync(browser, TestApp.Email, TestApp.Password);

        if (!recheckDue)
        {
            app.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value.ValidationInterval = TimeSpan.FromMinutes(30);
        }

        return (app, browser);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASignedInUserSeesTheErrorPageRatherThanABlankOne(bool recheckDue)
    {
        var (app, browser) = await SignedInAsync(recheckDue);
        await using var running = app;
        _database.GoDown();

        var response = await browser.GetAsync(AppAuthentication.UsersPath);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Something went wrong", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task APageThatNeedsNoDatabaseStillOpensWithoutTheAdminTab()
    {
        var (app, browser) = await SignedInAsync(recheckDue: false);
        await using var running = app;
        Assert.Contains("href=\"/users\"", await browser.GetStringAsync("/"));
        _database.GoDown();

        var response = await browser.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("href=\"/users\"", await response.Content.ReadAsStringAsync());
    }
}
