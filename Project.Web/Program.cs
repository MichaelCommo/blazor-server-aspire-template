using Microsoft.EntityFrameworkCore;
using Project.Data;
using Project.Web;
using Project.Web.Auth;
using Project.Web.Components;
using Project.Web.Status;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Before anything else that starts with the app: accounts and the cookie's encryption keys live in tables this creates.
builder.Services.AddHostedService<DatabaseMigrationService>();
builder.Services.AddHostedService<SeedUserService>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.AddAppAuthentication();
builder.Services.AddCascadingAuthenticationState();

var connectionString = builder.Configuration.GetConnectionString("appdb")
    ?? throw new InvalidOperationException("ConnectionStrings:appdb is not set.");
builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseNpgsql(connectionString));

// A circuit outlives its DI scope, so no service may hold a context. These open their own each time, so they can be singletons.
builder.Services.AddSingleton<DatabaseStatusQueries>();
builder.Services.AddSingleton<JobRunQueries>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// No UseForwardedHeaders: the Dockerfile's ASPNETCORE_FORWARDEDHEADERS_ENABLED adds it, and a second pass could trust a client-supplied value.
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

// Anonymous, because the login page needs its stylesheet.
app.MapStaticAssets().AllowAnonymous();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapAuthEndpoints();
app.MapDefaultEndpoints();

app.Run();
