# Developer Guide

How the app works and how to extend it. To get it running first, follow the [README](../README.md).
To put it on the internet, see [Putting it online](deploying.md).

- [Project structure](#project-structure)
- [Making it your own project](#making-it-your-own-project)
- [Tests](#tests)
- [Sign-in](#sign-in)
- [Configuration](#configuration)
- [Database](#database)
- [Background jobs](#background-jobs)

Run every command from the repository's own folder. Its `global.json` picks .NET 10; from anywhere
else, a newer SDK on your machine takes over and the web app may not start.

## Project structure

```
Project.slnx
├── Project.AppHost/          Aspire orchestrator (PostgreSQL + web + worker)
├── Project.Web/              Blazor Server UI, Auth/ sign-in and accounts
├── Project.Data/             EF Core context, migrations, Accounts/ user, Jobs/ last runs
├── Project.Worker/           Background jobs
├── Project.Tests/            xunit
└── Project.ServiceDefaults/  Shared Aspire config (telemetry, health)
```

A .NET 10 Aspire application: Blazor Server and a background worker over PostgreSQL.
`dotnet run --project Project.AppHost` starts all three, with a dashboard for logs, traces and metrics.

## Making it your own project

1. **Rename the projects.** In a Mac or Linux terminal, or Git Bash on Windows, with your own name in place of `YourApp`:

   ```bash
   NAME=YourApp
   git grep -lz 'Project\.' | xargs -0 perl -pi -e "s/\bProject\./$NAME./g"
   for item in Project.*; do mv "$item" "$NAME${item#Project}"; done
   for item in "$NAME".*/Project.*.csproj; do mv "$item" "${item%/*}/$NAME.${item##*/Project.}"; done
   ```

2. **Give it its own secrets.** Put a new GUID in `UserSecretsId` in the `Web` and `AppHost` project
   files. Otherwise every copy of this template on your machine shares one set of user secrets.

   Do this before you next start the app. The local database's password is stored under the
   `AppHost` ID, so a new ID cannot open a database that already exists. If that happens, put the
   old ID back or [reset the database](#resetting-locally).
3. **Pick your ports** if you run more than one copy at once: `Properties/launchSettings.json` in the
   `Web` and `AppHost` projects, and `.claude/launch.json`.

The app's name, colors and icon are covered in the [README](../README.md#make-it-yours).

## Tests

```bash
dotnet test Project.slnx
```

`TestDatabase` gives a test a real SQLite database built from the model, so keys and constraints
are enforced.

## Sign-in

ASP.NET Identity with a login page at `/account/login` and a cookie.

**Everything is gated.** Requiring sign-in is the fallback policy, so a page or endpoint needs it
unless it opts out with `[AllowAnonymous]`. The login page, `/account/logout`, `/Error`, the
`/alive` health probe and static files opt out.

- The cookie lasts 14 days and renews with use.
- Five wrong passwords lock an account for five minutes.
- The cookie's encryption keys are in the database, so a redeploy does not sign everyone out.

### Accounts

Admins add and remove people on the **Users** page (`/users`), which only admins see.

- **Adding someone** means typing their email and a temporary password, then giving them the
  password yourself. Passwords need six characters, with an upper-case and a lower-case letter.
- **Admins** can make someone else an admin, or take it away, and it applies at once. New people
  start as ordinary users. Nobody can remove or demote themselves, so there is always one admin.
- **An email** is also the user name, so any address works except one with a space in it.
- **Changing a password** is under the account menu at the top right (`/account/password`).
- **Signing out elsewhere:** after a password change or a removal, anywhere that account is
  still signed in is signed out within 30 minutes, including pages left open.

**Not built:** resetting a forgotten password. Until it is, an admin can remove the account and
add it again.

### Default accounts

The first admins come from `SeedUsers`. When the app starts and there is no admin, it creates each
account listed there and makes it an admin. Once there is one, `SeedUsers` is ignored.

| Where | Default accounts |
|---|---|
| Locally | `test@local.com` / `Password1`, from `appsettings.Development.json` |
| Fly | `SeedUsers__0__Email` and `SeedUsers__0__Password`, given to `deploy/bootstrap.sh` |

Never put a real account in `appsettings.json` or `appsettings.Development.json`: both are committed.

After a deploy, change the default account's password: see [Putting it online](deploying.md).

### Adding a page

Put it in `Components/Pages/`. That folder's `_Imports.razor` requires sign-in, and
`PageAuthorizationTests` fails if a routable page lacks it or is anonymous without being
listed there. Working screens are interactive with prerender off:

```razor
@page "/things"
@rendermode @(new InteractiveServerRenderMode(prerender: false))
```

Then add its tab to `Components/Layout/MainLayout.razor`.

## Configuration

| Key | Default | Notes |
|---|---|---|
| `SeedUsers:n:Email`, `Password` | a local account in Development | The first admins, used only while there is no admin. Never commit a real one. |
| `ConnectionStrings:appdb` | from Aspire | PostgreSQL. Required. |

**Malformed configuration stops the boot, by setting name:** a `SeedUsers` entry with only
half its values or a password that breaks the rules, or no connection string. **Absence
degrades instead:** with no admin and none listed, the app boots and logs a warning.

## Database

`AppDbContext` has the ASP.NET Identity tables (`AspNet*`), `DataProtectionKeys`, which encrypts
the sign-in cookie, and `JobRuns`, which says when each background job last ran.
`DatabaseMigrationService` applies migrations when the web app starts, so restarting it is enough.

### Adding a table

1. An entity class in `Project.Data`:

   ```csharp
   public sealed class Invoice
   {
       public int Id { get; set; }
       public string Number { get; set; } = "";
   }
   ```

2. A `DbSet` on `AppDbContext`, and an `IEntityTypeConfiguration<T>` if it needs one
   (configurations are picked up automatically).
3. The migration, after a `dotnet build`:

   ```bash
   dotnet ef migrations add YourMigrationName --project Project.Data
   ```

   Run it exactly as shown, without `--startup-project`: the Data project stands alone via
   `DesignTimeDbContextFactory`. If `dotnet ef` is missing, install it with
   `dotnet tool install --global dotnet-ef`.

### Reading and writing

Data goes through a service that takes `IDbContextFactory<AppDbContext>` and opens a
short-lived context per operation, as `DatabaseStatusQueries` does:

```csharp
public sealed class InvoiceQueries(IDbContextFactory<AppDbContext> contexts)
{
    public async Task<List<Invoice>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        return await db.Invoices.OrderBy(invoice => invoice.Number).ToListAsync(cancellationToken);
    }
}
```

Register it with `AddSingleton` in `Program.cs`, then `@inject` it into a page.

Never inject `AppDbContext` itself into a component: a Blazor Server circuit outlives the DI
scope.

### Resetting locally

Postgres uses a Docker volume, so data survives restarts. To wipe it, stop the app and find the
volume. Each copy of the template has its own, named after its AppHost project:

```bash
docker volume ls --filter name=project.apphost
```

Then remove it by name with `docker volume rm`. The next start recreates the tables and the first
admin. If Docker says the volume is in use, remove the stopped Postgres container it names first.

## Background jobs

`Project.Worker` is a program of its own for work that shouldn't wait for someone to open a page. It
shares the database with the web app, so a slow or failing job doesn't affect the site.

`ExampleJob` stands in for real work. Every ten seconds it writes the time to its row in `JobRuns`,
which the home page shows.

**To add a job**, copy `ExampleJob.cs`, change its `Name` and `Interval`, and put the work at the start of
`RunOnceAsync`. The rest of that method records the run for the home page. Then register the job in
`Project.Worker/Program.cs`:

```csharp
builder.Services.AddHostedService<InvoiceReminderJob>();
```

- **A run that fails** is logged, and tried again at the next interval.
- **Every job also runs when the worker starts**, so a restart or a deploy runs it early. If that
  matters, for example because it sends email, have it check `JobRuns` first.
- **Run only one worker.** Two would each run every job.
- **Only the web app creates tables.** Locally the worker waits for it. Online it doesn't, so a run
  that comes too early fails and is tried again.

### Removing the example

Do this once you have a job of your own. If you don't want any, [remove the worker](#removing-the-worker)
instead, or the home page keeps an empty "Background jobs" card.

1. Delete `ExampleJob.cs`, `ExampleJobTests.cs` and the example's line in `Project.Worker/Program.cs`.
2. The home page goes on showing its last run until the row is gone. [Add a migration](#adding-a-table),
   which will be empty, and put this in its `Up` method:

   ```csharp
   migrationBuilder.Sql("""DELETE FROM "JobRuns" WHERE "Name" = 'example';""");
   ```

### Removing the worker

1. Delete the `Project.Worker` and `Project.Data/Jobs` folders, and these files:
   - `Project.Tests/ExampleJobTests.cs`
   - `Project.Web/Components/BackgroundJobs.razor`
   - `Project.Web/Status/JobRunQueries.cs`
2. Take out what mentioned them:

   | File | What to remove |
   |---|---|
   | `Project.slnx`, `Project.Tests/Project.Tests.csproj` | The `Project.Worker` line |
   | `Project.AppHost/Program.cs` | The `worker` block |
   | `Project.Web/Program.cs` | The `JobRunQueries` line |
   | `Project.Web/Components/_Imports.razor` | The `Project.Data.Jobs` line |
   | `Project.Web/Components/Pages/Home.razor` | `<BackgroundJobs />` and the `@if` around it |
   | `Project.Data/AppDbContext.cs` | The `JobRuns` line and `using Project.Data.Jobs` |
   | `Dockerfile` | The line that publishes `Project.Worker` |
   | `fly.toml` | The `worker` line under `[processes]`, and its `[[vm]]` section |

3. [Add a migration](#adding-a-table), which drops the `JobRuns` table.
