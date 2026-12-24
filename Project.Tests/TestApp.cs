using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Project.Data;
using Project.Web.Auth;
using Project.Web.Components;
using Project.Web.Status;

namespace Project.Tests;

/// <summary>The app's own sign-in, pages and seeding, in Production, over a SQLite database.</summary>
public sealed partial class TestApp : IAsyncDisposable
{
    public const string Email = "someone@example.test";
    public const string Password = "a-test-password-A";
    public const string UnmarkedPath = "/unmarked";

    private readonly WebApplication _app;

    private TestApp(WebApplication app) => _app = app;

    public static (string Key, string Value)[] OneUser =>
        [("SeedUsers:0:Email", Email), ("SeedUsers:0:Password", Password)];

    public IServiceProvider Services => _app.Services;

    public static async Task<TestApp> StartAsync(TestDatabase database, params (string Key, string Value)[] settings)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ApplicationName = typeof(App).Assembly.GetName().Name,
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value));

        builder.Services.AddHostedService<SeedUserService>();
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseSqlite(database.Connection));
        builder.Services.AddSingleton<DatabaseStatusQueries>();
        builder.AddDefaultHealthChecks();
        builder.AddAppAuthentication();

        // The app re-checks a session against its account every 30 minutes; here every request does.
        builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        var app = builder.Build();
        app.UseExceptionHandler("/Error", createScopeForErrors: true);
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
        app.MapAuthEndpoints();
        app.MapDefaultEndpoints();
        app.MapGet(UnmarkedPath, (HttpContext context) => context.User.Identity!.Name);

        try
        {
            await app.StartAsync();
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        return new TestApp(app);
    }

    /// <summary>Keeps cookies as a browser does, and shows redirects rather than following them.</summary>
    public HttpClient NewBrowser() =>
        new(new CookieHandler(_app.GetTestServer().CreateHandler())) { BaseAddress = new Uri("https://localhost") };

    public static Task<HttpResponseMessage> SignInAsync(
        HttpClient browser, string email, string password, string query = "") =>
        SubmitAsync(browser, AppAuthentication.SignInPath + query, "login",
            ("Input.Email", email), ("Input.Password", password));

    public static Task<HttpResponseMessage> ChangePasswordAsync(
        HttpClient browser, string current, string @new, string? confirm = null) =>
        SubmitAsync(browser, AppAuthentication.ChangePasswordPath, "change-password",
            ("Input.Current", current), ("Input.New", @new), ("Input.Confirm", confirm ?? @new));

    public static Task<HttpResponseMessage> AddUserAsync(HttpClient browser, string email, string password) =>
        SubmitAsync(browser, AppAuthentication.UsersPath, "add-user", ("Input.Email", email), ("Input.Password", password));

    /// <summary>Presses a button on the Users page: <c>RemoveId</c>, <c>MakeAdminId</c> or <c>RemoveAdminId</c>.</summary>
    public static Task<HttpResponseMessage> ChangeUserAsync(HttpClient browser, string button, string id) =>
        SubmitAsync(browser, AppAuthentication.UsersPath, "change-user", (button, id));

    private static async Task<HttpResponseMessage> SubmitAsync(
        HttpClient browser, string path, string form, params (string Name, string Value)[] fields)
    {
        // Any page's token will do, and this one opens for someone the form's own page turns away.
        var page = await browser.GetStringAsync(
            path == AppAuthentication.UsersPath ? AppAuthentication.ChangePasswordPath : path);
        var token = AntiforgeryToken().Match(page).Groups[1].Value;

        return await browser.PostAsync(path, new FormUrlEncodedContent(
        [
            new("_handler", form),
            new("__RequestVerificationToken", token),
            .. fields.Select(field => KeyValuePair.Create(field.Name, field.Value)),
        ]));
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    private sealed class CookieHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private readonly CookieContainer _cookies = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var cookies = _cookies.GetCookieHeader(request.RequestUri!);
            if (cookies.Length > 0)
            {
                request.Headers.Add("Cookie", cookies);
            }

            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var set))
            {
                foreach (var cookie in set)
                {
                    _cookies.SetCookies(request.RequestUri!, cookie);
                }
            }

            return response;
        }
    }
}
