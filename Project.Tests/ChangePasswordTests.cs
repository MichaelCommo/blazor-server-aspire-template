using System.Net;
using Project.Web.Auth;

namespace Project.Tests;

public sealed class ChangePasswordTests : IDisposable
{
    private const string NewPassword = "a-new-password-N";

    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private Task<TestApp> StartAsync() => TestApp.StartAsync(_database, TestApp.OneUser);

    private static async Task<HttpClient> SignedInAsync(TestApp app)
    {
        var browser = app.NewBrowser();
        await TestApp.SignInAsync(browser, TestApp.Email, TestApp.Password);
        return browser;
    }

    private static async Task<bool> CanSignInAsync(TestApp app, string password) =>
        (await TestApp.SignInAsync(app.NewBrowser(), TestApp.Email, password)).StatusCode == HttpStatusCode.Redirect;

    [Fact]
    public async Task AVisitorIsSentToTheLoginPage()
    {
        await using var app = await StartAsync();

        var response = await app.NewBrowser().GetAsync(AppAuthentication.ChangePasswordPath);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(AppAuthentication.SignInPath, response.Headers.Location!.AbsolutePath);
    }

    [Fact]
    public async Task TheNewPasswordReplacesTheOldOne()
    {
        await using var app = await StartAsync();

        var response = await TestApp.ChangePasswordAsync(await SignedInAsync(app), TestApp.Password, NewPassword);

        Assert.Contains("Your password is changed.", await response.Content.ReadAsStringAsync());
        Assert.True(await CanSignInAsync(app, NewPassword));
        Assert.False(await CanSignInAsync(app, TestApp.Password));
    }

    [Fact]
    public async Task YouStaySignedInAndYourOtherSessionsEnd()
    {
        await using var app = await StartAsync();
        var here = await SignedInAsync(app);
        var elsewhere = await SignedInAsync(app);

        await TestApp.ChangePasswordAsync(here, TestApp.Password, NewPassword);

        Assert.Equal(HttpStatusCode.OK, (await here.GetAsync(TestApp.UnmarkedPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await elsewhere.GetAsync(TestApp.UnmarkedPath)).StatusCode);
    }

    [Theory]
    [InlineData("not-my-password-X", NewPassword, NewPassword, "Your current password is wrong.")]
    [InlineData(TestApp.Password, NewPassword, "something-else-S", "The new passwords don&#x27;t match.")]
    [InlineData(TestApp.Password, NewPassword, "", "The new passwords don&#x27;t match.")]
    [InlineData(TestApp.Password, "Ab", "Ab", "at least 6 characters")]
    [InlineData(TestApp.Password, "all-lower-case", "all-lower-case", "at least one uppercase")]
    [InlineData("", NewPassword, NewPassword, "Enter your current password.")]
    [InlineData(TestApp.Password, "", "", "Enter a new password.")]
    public async Task ARefusalSaysWhyAndChangesNothing(string current, string @new, string confirm, string expected)
    {
        await using var app = await StartAsync();

        var response = await TestApp.ChangePasswordAsync(await SignedInAsync(app), current, @new, confirm);
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expected, page);
        Assert.DoesNotContain("Your password is changed.", page);
        Assert.True(await CanSignInAsync(app, TestApp.Password));
    }

    [Fact]
    public async Task WhatWasTypedIsNotSentBackInThePage()
    {
        await using var app = await StartAsync();

        var response = await TestApp.ChangePasswordAsync(
            await SignedInAsync(app), "a-mistyped-current-C", NewPassword, "a-mistyped-confirm-D");
        var page = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("a-mistyped-current-C", page);
        Assert.DoesNotContain(NewPassword, page);
        Assert.DoesNotContain("a-mistyped-confirm-D", page);
    }
}
