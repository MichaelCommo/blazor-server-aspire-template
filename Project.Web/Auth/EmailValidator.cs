using Microsoft.AspNetCore.Identity;
using Project.Data.Accounts;

namespace Project.Web.Auth;

/// <summary>
/// Refuses an email with a space in it. Browsers never send one from an email box, so its owner could not sign in.
/// </summary>
public sealed class EmailValidator : IUserValidator<ApplicationUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user) =>
        Task.FromResult(user.Email?.Any(char.IsWhiteSpace) == true
            ? IdentityResult.Failed(manager.ErrorDescriber.InvalidEmail(user.Email))
            : IdentityResult.Success);
}
