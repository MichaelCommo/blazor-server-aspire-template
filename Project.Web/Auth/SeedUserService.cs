using Microsoft.AspNetCore.Identity;
using Project.Data;
using Project.Data.Accounts;

namespace Project.Web.Auth;

/// <summary>
/// Makes the first admins from <c>SeedUsers</c>. Admins add everyone else on the Users page, so once there is an admin this
/// does nothing: a removed account stays removed, and a password changed in the app stays changed.
/// </summary>
public sealed class SeedUserService(
    IServiceProvider serviceProvider,
    IConfiguration configuration,
    ILogger<SeedUserService> logger) : IHostedService
{
    public const string SectionName = "SeedUsers";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        if ((await users.GetUsersInRoleAsync(AppAuthentication.AdminRole)).Count > 0)
        {
            return;
        }

        var entries = configuration.GetSection(SectionName).GetChildren().ToList();
        if (entries.Count == 0)
        {
            logger.LogWarning("There is no admin, so nobody can add accounts. Set an Email and a Password under {Section}:0.", SectionName);
            return;
        }

        // All or nothing: an admin made before a later entry is refused would stop the corrected list from being read.
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync(AppAuthentication.AdminRole))
        {
            ThrowIfRefused(SectionName, await roles.CreateAsync(new IdentityRole(AppAuthentication.AdminRole)));
        }

        foreach (var entry in entries)
        {
            await SeedAsync(users, entry);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // Problems are reported by setting name, never by value: one of the values is a password.
    private async Task SeedAsync(UserManager<ApplicationUser> users, IConfigurationSection entry)
    {
        var email = entry["Email"];
        var password = entry["Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException($"{entry.Path} needs both an Email and a Password.");
        }

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        ThrowIfRefused(entry.Path, await users.CreateAsync(user, password));
        ThrowIfRefused(entry.Path, await users.AddToRoleAsync(user, AppAuthentication.AdminRole));
        logger.LogInformation("The account in {Entry} is an admin.", entry.Path);
    }

    private static void ThrowIfRefused(string setting, IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"{setting} was refused: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }
}
