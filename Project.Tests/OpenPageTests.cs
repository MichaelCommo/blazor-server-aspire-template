using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Project.Data.Accounts;
using Project.Web.Auth;

namespace Project.Tests;

/// <summary>A page left open stays connected without requesting anything, so only its own check can sign it out.</summary>
public sealed class OpenPageTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task ItStaysSignedInUntilThePasswordChanges()
    {
        await using var app = await TestApp.StartAsync(_database, TestApp.OneUser);
        var page = await OpenPageAsync(app);

        Assert.True(await StillSignedInAsync(app, page));

        await WithUserAsync(app, (users, user) => users.ChangePasswordAsync(user, TestApp.Password, "a-new-password-N"));
        Assert.False(await StillSignedInAsync(app, page));
    }

    [Fact]
    public async Task ItIsSignedOutOnceTheAccountIsRemoved()
    {
        await using var app = await TestApp.StartAsync(_database, TestApp.OneUser);
        var page = await OpenPageAsync(app);

        await WithUserAsync(app, (users, user) => users.DeleteAsync(user));

        Assert.False(await StillSignedInAsync(app, page));
    }

    [Fact]
    public async Task TheAppUsesThisCheck()
    {
        await using var app = await TestApp.StartAsync(_database, TestApp.OneUser);
        await using var scope = app.Services.CreateAsyncScope();

        Assert.IsType<AppAuthenticationStateProvider>(scope.ServiceProvider.GetRequiredService<AuthenticationStateProvider>());
    }

    private static async Task<ClaimsPrincipal> OpenPageAsync(TestApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(TestApp.Email);
        return await scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>().CreateUserPrincipalAsync(user!);
    }

    private static async Task WithUserAsync(TestApp app, Func<UserManager<ApplicationUser>, ApplicationUser, Task<IdentityResult>> change)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await change(users, (await users.FindByEmailAsync(TestApp.Email))!)).Succeeded);
    }

    private static Task<bool> StillSignedInAsync(TestApp app, ClaimsPrincipal page) =>
        new CheckNow(app.Services.GetRequiredService<ILoggerFactory>(), app.Services.GetRequiredService<IServiceScopeFactory>())
            .RunAsync(page);

    private sealed class CheckNow(ILoggerFactory loggerFactory, IServiceScopeFactory scopes)
        : AppAuthenticationStateProvider(loggerFactory, scopes)
    {
        public Task<bool> RunAsync(ClaimsPrincipal user) =>
            ValidateAuthenticationStateAsync(new AuthenticationState(user), CancellationToken.None);
    }
}
