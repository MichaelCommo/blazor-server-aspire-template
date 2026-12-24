# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Workflow Rules

**Always get explicit user confirmation before committing or creating a PR.** After making code changes, ask the user to test in their browser/IDE. Wait for their explicit go-ahead (e.g. "looks good, submit it") before running `/submit-pr` or creating any git commits. A clean build is not evidence that a feature works — do not assume changes are ready just because automated checks pass.

**Approval is per-commit and never standing.** Being told to commit once does not authorize the next commit, and neither does completing a task that was asked for. This applies equally to pushing, opening PRs, and rewriting history. Do the work, stop at the staging boundary, report what changed, and ask again.

## Build & Run Commands

Run these from the repository root. `global.json` pins the .NET 10 SDK and only applies there; started from another folder on a machine that also has a newer SDK, Aspire mixes the two and the web app never starts.

```bash
# Build
dotnet build Project.slnx

# Test
dotnet test Project.slnx

# Run via Aspire (dashboard + web UI + worker + PostgreSQL; needs Docker)
dotnet run --project Project.AppHost/Project.AppHost.csproj
```

The app is at `http://localhost:5187`. Sign in with the account under `SeedUsers` in `Project.Web/appsettings.Development.json`.

## Architecture

A .NET 10 Aspire application: a Blazor Server web app and a background worker, sharing a PostgreSQL database.

```
Project.AppHost (Aspire orchestrator: PostgreSQL + web + worker)
├── Project.Web (Blazor Server UI + Auth/)
└── Project.Worker (background jobs)

Web and Worker → reference Project.Data (EF Core + PostgreSQL) and Project.ServiceDefaults (OpenTelemetry, health checks)
Project.Tests → references Web and Worker
```

### Sign-in gates the whole app

`builder.AddAppAuthentication()` (`Web/Auth/`) sets up ASP.NET Identity (`ApplicationUser`, `IdentityRole`) with a cookie, and makes "signed in" the **fallback policy**, so a page or endpoint is gated unless it carries `[AllowAnonymous]`. Only `/account/login`, `/account/logout`, `/Error`, `/alive` and static files are anonymous. There is one role, `Admin`; a signed-in user without it is sent to `/account/no-access`.

- **Accounts are invite-only.** Admins add and remove them, and make or unmake other admins, at `/users`. `SeedUserService` only makes the first admins: it reads `SeedUsers` while there is no admin and ignores it afterwards, so a removed account does not come back. Nobody can remove or demote themselves and changes run one at a time, so one admin always remains. Signed-in users change their own password at `/account/password`; there is no registration or reset page.
- **Gate admin pages with `[Authorize(Policy = AppAuthentication.AdminPolicy)]`, never `Roles`.** The policy asks the database; the role in the cookie can be 30 minutes old.
- **`AppAuthenticationStateProvider` re-checks open pages every 30 minutes**, as the cookie does on requests. Without it, a page left open outlives a password change or a removal.
- **Malformed configuration fails the boot, by setting name and never by value; absence degrades.** Half a `SeedUsers` entry, or a password Identity refuses, throws and creates none of them. No admin and none listed boots with a warning. New settings follow the same rule.
- **Never commit a real account.** The one in `appsettings.Development.json` is for local use only: that file is read only in Development and `.dockerignore` keeps it out of the image. A deployed app gets `SeedUsers` from Fly's secrets, and `SeedUserTests` fails if `appsettings.json` gains any.
- **Pages live in `Components/Pages/`**, whose `_Imports.razor` applies `[Authorize]`. `PageAuthorizationTests` fails on a routable page without it, or an anonymous one that isn't listed in the test.
- **`Login.razor`, `ChangePassword.razor` and `Users.razor` must stay static** (no render mode): a cookie can only be set on a plain request, and Identity's context must not outlive one. All three clear the passwords before drawing the form again, or they would be in the page's HTML. `LoginLayout` is bare, so the login page draws its own chrome.
- **The email is the user name**, so `AllowedUserNameCharacters` is empty; the default list refuses `o'brien@`. `EmailValidator` refuses spaces instead.
- **`Error.razor` must not need the database.** It uses the bare `LoginLayout`, and the cookie's re-check is skipped while it is drawn. `MainLayout` catches a failed admin check for the same reason: every page draws it.
- **It is built to face the internet:** wrong passwords lock the account, the login form gives one answer for every failure and takes as long to give it, `SafeReturnUrl` refuses anything but a path on this site, and sign-out checks its antiforgery token. There is no rate limiting.
- **The cookie is named** `.Project.Auth`. Browsers share localhost cookies across ports, so under Identity's default name two apps running locally would sign each other out.
- **The router is static**, so every navigation is a request that endpoint authorization sees first; `AuthorizeRouteView`'s `NotAuthorized` is dormant, kept so the guard exists if the router ever takes a render mode. Don't delete it and don't count it as a second live layer.
- **`DatabaseMigrationService` is registered first** in `Program.cs`. Hosted services start in order, and both the seeding and the Data Protection keys need tables it creates.

### Data access

> **Never inject a scoped `AppDbContext` into a component.** Blazor Server circuits outlive the DI scope. One is registered, for Identity's stores only. Everything else goes through a service over `IDbContextFactory<AppDbContext>`, which opens a short-lived context per operation; `DatabaseStatusQueries` is the pattern. Such a service holds no state, so it can be a singleton.

`OnModelCreating` calls `ApplyConfigurationsFromAssembly`, so an `IEntityTypeConfiguration<T>` added to the Data project is picked up without registration. `DatabaseMigrationService` applies migrations on startup; an exception there aborts host startup, so a migration that refuses to run takes the app down.

Working screens are interactive with `prerender: false`, so a component initialises once rather than twice. A `<PageTitle>` in such a page never reaches the static `HeadOutlet`; the title falls back to the one in `App.razor`.

### Background worker

`Project.Worker` runs jobs as `BackgroundService`s, with no web server and no signed-in user. `ExampleJob` is the pattern: it catches every exception unless the worker is stopping, because one that escapes a job stops the whole worker. Don't exempt `OperationCanceledException` instead: a timed-out web request throws that too. `JobRuns` holds one row per job, updated in place, never one per run.

- **Only the web app applies migrations.** In the AppHost the worker waits for the web app's `/alive`, which answers once they are done. On Fly nothing waits, so a job must survive a missing table and try again.
- **One worker only.** Nothing locks a job, so a second would run each one twice.
- **The worker sets its content root to its own folder.** The Docker image starts both programs from the web app's, and it would otherwise read that `appsettings.json`.

### Adding a Migration

```bash
dotnet ef migrations add YourMigrationName --project Project.Data
```

Do **not** pass `--startup-project`: Web does not reference `Microsoft.EntityFrameworkCore.Design`. Verify migrations against real Postgres, not just `dotnet test`: the tests build the schema from the model on SQLite and never execute migration SQL.

### Deployment

Fly app `your-app`, with Postgres in `your-app-db`: placeholders, to be renamed in `fly.toml` and `deploy/bootstrap.sh`. `deploy/bootstrap.sh` creates both and does the first deploy, and `fly deploy` does later ones. There is no CI. `fly.toml` has a health check on `/alive`, which `ServiceDefaults` maps anonymously in every environment for that purpose. The web app and the worker are two `[processes]` from one image: `fly.toml` replaces the Dockerfile's `CMD`, never its `ENTRYPOINT`. One machine each: there are no sticky sessions on Fly's proxy, and jobs are not locked.

The bootstrap skips whatever already exists, so running it again never changes the database. Its disk is grown by hand: see `docs/deploying.md`.
