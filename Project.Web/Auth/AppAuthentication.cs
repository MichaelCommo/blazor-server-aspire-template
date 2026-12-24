using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Project.Data;
using Project.Data.Accounts;

namespace Project.Web.Auth;

public static class AppAuthentication
{
    public const string HomePath = "/";
    public const string SignInPath = "/account/login";
    public const string SignOutPath = "/account/logout";
    public const string ChangePasswordPath = "/account/password";
    public const string NoAccessPath = "/account/no-access";
    public const string UsersPath = "/users";

    public const string AdminRole = "Admin";

    /// <summary>For pages only admins may use. Not <c>Roles = AdminRole</c>, which would trust the cookie.</summary>
    public const string AdminPolicy = "Admin";

    /// <summary>Accounts, the sign-in cookie, and a fallback policy that gates every endpoint unless it opts out.</summary>
    public static void AddAppAuthentication(this WebApplicationBuilder builder)
    {
        // Identity's stores want a scoped context. Only sign-in uses it, inside one request; components never inject it.
        builder.Services.AddScoped(services =>
            services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext());

        builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // The email is the user name, and the default list refuses real ones such as o'brien@ and josé@.
                // EmailValidator refuses the spaces that the list used to.
                options.User.AllowedUserNameCharacters = "";
                options.Password.RequireDigit = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 6;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddUserValidator<EmailValidator>()
            .AddDefaultTokenProviders();

        builder.Services.ConfigureApplicationCookie(options =>
        {
            // Named, because browsers share localhost cookies across ports: under Identity's default name,
            // signing in here would sign you out of any other Identity app running locally.
            options.Cookie.Name = ".Project.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;

            // Local development is plain http, where a browser drops an Always-secure cookie.
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

            options.LoginPath = SignInPath;
            options.LogoutPath = SignOutPath;
            options.AccessDeniedPath = NoAccessPath;

            // The re-check reads the database. On the error page it would fail again when the database is what broke.
            options.Events.OnValidatePrincipal = context =>
                context.HttpContext.Features.Get<IExceptionHandlerFeature>() is null
                    ? SecurityStampValidator.ValidatePrincipalAsync(context)
                    : Task.CompletedTask;
        });

        builder.Services.AddScoped<AuthenticationStateProvider, AppAuthenticationStateProvider>();

        builder.Services.AddDataProtection()
            .SetApplicationName("Project.Web")
            .PersistKeysToDbContext<AppDbContext>();

        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AdminPolicy, policy => policy.AddRequirements(new AdminRequirement()));
        builder.Services.AddSingleton<IAuthorizationHandler, AdminRequirementHandler>();
    }

    public static void MapAuthEndpoints(this WebApplication app)
    {
        // POST, so a prefetch or an <img> tag cannot sign anyone out.
        app.MapPost(SignOutPath, async (
            HttpContext context,
            IAntiforgery antiforgery,
            SignInManager<ApplicationUser> signInManager) =>
        {
            // An expired session has nothing to end, and its page's token no longer validates.
            if (context.User.Identity?.IsAuthenticated != true)
            {
                return Results.Redirect(SignInPath);
            }

            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.BadRequest();
            }

            await signInManager.SignOutAsync();
            return Results.Redirect(SignInPath);
        })
            .AllowAnonymous();
    }

    /// <summary>
    /// Only a path on this site. Anything else would let a crafted login link send someone elsewhere after they sign in.
    /// </summary>
    public static string SafeReturnUrl(string? returnUrl) =>
        // Browsers read a leading "/\" as "//", and drop tabs and newlines before looking.
        returnUrl is ['/', not ('/' or '\\'), ..] && !returnUrl.Any(char.IsControl)
            ? returnUrl
            : HomePath;
}
