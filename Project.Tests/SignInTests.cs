using System.Net;
using Project.Web.Auth;

namespace Project.Tests;

public sealed class SignInTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private Task<TestApp> StartAsync() => TestApp.StartAsync(_database, TestApp.OneUser);

    // --- The gate ---

    [Theory]
    [InlineData("/")]
    [InlineData(TestApp.UnmarkedPath)]
    public async Task AVisitorIsSentToTheLoginPageAndBackAfterwards(string path)
    {
        await using var app = await StartAsync();

        var response = await app.NewBrowser().GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(
            $"{AppAuthentication.SignInPath}?ReturnUrl={Uri.EscapeDataString(path)}",
            response.Headers.Location!.PathAndQuery);
    }

    [Theory]
    [InlineData(AppAuthentication.SignInPath)]
    [InlineData("/alive")]
    public async Task TheLoginPageAndTheLivenessProbeNeedNoSession(string path)
    {
        await using var app = await StartAsync();

        Assert.Equal(HttpStatusCode.OK, (await app.NewBrowser().GetAsync(path)).StatusCode);
    }

    // --- Signing in ---

    [Fact]
    public async Task TheRightPasswordLetsYouIn()
    {
        await using var app = await StartAsync();
        var browser = app.NewBrowser();

        var response = await TestApp.SignInAsync(browser, TestApp.Email, TestApp.Password);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(TestApp.Email, await browser.GetStringAsync(TestApp.UnmarkedPath));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).StatusCode);
    }

    [Theory]
    [InlineData(TestApp.Email, "wrong")]
    [InlineData("nobody@example.test", TestApp.Password)]
    public async Task AWrongPasswordAndAnUnknownEmailReadTheSame(string email, string password)
    {
        await using var app = await StartAsync();
        var browser = app.NewBrowser();

        var response = await TestApp.SignInAsync(browser, email, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid email or password.", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync(TestApp.UnmarkedPath)).StatusCode);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData(TestApp.Email, "")]
    [InlineData("", TestApp.Password)]
    public async Task AHalfFilledFormAsksForTheRest(string email, string password)
    {
        await using var app = await StartAsync();

        var response = await TestApp.SignInAsync(app.NewBrowser(), email, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Enter your email and password.", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(TestApp.Email)]
    [InlineData("")]
    public async Task ARefusedPasswordIsNotSentBackInThePage(string email)
    {
        await using var app = await StartAsync();

        var response = await TestApp.SignInAsync(app.NewBrowser(), email, "a-mistyped-password");

        Assert.DoesNotContain("a-mistyped-password", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RepeatedWrongPasswordsLockTheAccountEvenForTheRightOne()
    {
        await using var app = await StartAsync();
        var browser = app.NewBrowser();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await TestApp.SignInAsync(browser, TestApp.Email, "wrong");
        }

        var response = await TestApp.SignInAsync(browser, TestApp.Email, TestApp.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // --- Where sign-in sends you ---

    [Fact]
    public async Task SigningInReturnsYouToThePageYouAskedFor()
    {
        await using var app = await StartAsync();

        var response = await TestApp.SignInAsync(
            app.NewBrowser(), TestApp.Email, TestApp.Password, "?ReturnUrl=%2Funmarked%3Fa%3D1");

        Assert.Equal(new Uri("https://localhost/unmarked?a=1"), new Uri(new Uri("https://localhost"), response.Headers.Location!));
    }

    [Theory]
    [InlineData("%2F%2Fevil.example")]
    [InlineData("%2F%5Cevil.example")]
    [InlineData("https%3A%2F%2Fevil.example")]
    public async Task ACraftedLoginLinkCannotSendYouElsewhere(string returnUrl)
    {
        await using var app = await StartAsync();

        var response = await TestApp.SignInAsync(
            app.NewBrowser(), TestApp.Email, TestApp.Password, $"?ReturnUrl={returnUrl}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("localhost", new Uri(new Uri("https://localhost"), response.Headers.Location!).Host);
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("/things?id=1#top", "/things?id=1#top")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("things", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("/\t/evil.example", "/")]
    [InlineData("https://evil.example", "/")]
    [InlineData("javascript:alert(1)", "/")]
    public void OnlyAPathOnThisSiteIsReturnedTo(string? returnUrl, string expected) =>
        Assert.Equal(expected, AppAuthentication.SafeReturnUrl(returnUrl));

    // --- Signing out ---

    [Fact]
    public async Task SignOutRefusesARequestWithoutAnAntiforgeryToken()
    {
        await using var app = await StartAsync();
        var browser = app.NewBrowser();
        await TestApp.SignInAsync(browser, TestApp.Email, TestApp.Password);

        var response = await browser.PostAsync(AppAuthentication.SignOutPath, content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(TestApp.UnmarkedPath)).StatusCode);
    }

    [Fact]
    public async Task AGetDoesNotSignYouOut()
    {
        await using var app = await StartAsync();
        var browser = app.NewBrowser();
        await TestApp.SignInAsync(browser, TestApp.Email, TestApp.Password);

        var response = await browser.GetAsync(AppAuthentication.SignOutPath);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(TestApp.UnmarkedPath)).StatusCode);
    }

    [Fact]
    public async Task SigningOutAfterTheSessionExpiredGoesToTheLoginPage()
    {
        await using var app = await StartAsync();

        var response = await app.NewBrowser().PostAsync(AppAuthentication.SignOutPath, content: null);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(AppAuthentication.SignInPath, response.Headers.Location!.OriginalString);
    }
}
