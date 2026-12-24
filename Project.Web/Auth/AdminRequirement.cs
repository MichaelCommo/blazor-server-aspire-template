using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Project.Data;

namespace Project.Web.Auth;

public sealed class AdminRequirement : IAuthorizationRequirement;

/// <summary>
/// Asks the database rather than the cookie, whose copy of the role can be 30 minutes old: long enough for someone who is
/// no longer an admin to remove the ones who are.
/// </summary>
public sealed class AdminRequirementHandler(IDbContextFactory<AppDbContext> contextFactory) : AuthorizationHandler<AdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        if (context.User.FindFirstValue(ClaimTypes.NameIdentifier) is not { } userId)
        {
            return;
        }

        // Its own context, because the layout and the page ask at the same time.
        await using var db = await contextFactory.CreateDbContextAsync();
        var isAdmin = await db.UserRoles.AnyAsync(membership => membership.UserId == userId
            && db.Roles.Any(role => role.Id == membership.RoleId && role.Name == AppAuthentication.AdminRole));

        if (isAdmin)
        {
            context.Succeed(requirement);
        }
    }
}
