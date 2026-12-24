# Putting It Online

This puts the app on the internet with [Fly.io](https://fly.io), a hosting service. Fly charges for
what you use, so look at its [pricing](https://fly.io/docs/about/pricing/) first.

Get the app running on your own computer before you start: see the [README](../README.md).

## Step 1: Get set up with Fly

1. Create an account at [fly.io](https://fly.io).
2. Install its command-line tool, [`flyctl`](https://fly.io/docs/flyctl/install/).
3. Sign in:

   ```bash
   fly auth login
   ```

The script in step 3 needs a bash shell. Mac and Linux have one. On Windows, use Git Bash, which
comes with Git.

## Step 2: Choose a name

Your app's address will be `https://<name>.fly.dev`, and nobody else on Fly can already be using
the name.

Replace `your-app` with your name in both of these files:

- `fly.toml`
- `deploy/bootstrap.sh`, where it appears twice; keep the `-db` on the end of the second one

## Step 3: Run the script

Put in your own email and a password. This is the first admin of the online app, so choose a real
password, not the one from your computer. It needs six characters, with an upper-case and a
lower-case letter.

```bash
SeedUsers__0__Email='you@example.com' SeedUsers__0__Password='...' ./deploy/bootstrap.sh
```

Keep the single quotes. Without them the terminal can change characters such as `$` before the app
sees them. The password can't contain a single quote itself.

It creates the app and its database, connects them, and puts the app online. When it finishes, it
prints the address.

If it stops partway, fix what it says and run it again: it skips what is already done.

## Step 4: Change the password

The password you just used has been in your terminal and in Fly's settings, so replace it:

1. Sign in at your app's address.
2. Click the round button at the top right, then **Change password**.
3. Remove the old one from Fly:

   ```bash
   fly secrets unset SeedUsers__0__Email SeedUsers__0__Password
   ```

## Updating it later

After you change something, put the new version online with:

```bash
fly deploy --remote-only --ha=false
```

Nothing goes online by itself. If the new version does not start, the deploy fails and says so.

## Technical notes

- **Two programs, one machine each.** `fly.toml` runs the web app and the background worker from the
  same image, on separate machines, and Fly charges for both. If you don't want background jobs,
  [remove the worker](developer-guide.md#removing-the-worker).
- **Never add a second machine to either.** Blazor Server keeps state in a WebSocket connection and
  Fly's proxy has no sticky sessions, so scale up, not out. A second worker would run every job twice.
- **Organization.** The script uses your personal Fly organization unless `FLY_ORG` names another.
- **Health check.** `fly.toml` checks `/alive`, which is how a release that does not start fails the
  deploy instead of reporting success. It covers the web app only. For the worker, look at the last run
  on the home page, or at `fly logs`.

### Database storage

The database starts with a 5 GB disk. To make it bigger, look up the disk's ID, with your own
name in place of `your-app`:

```bash
fly volumes list -a your-app-db
```

Then give it a new size, in GB:

```bash
fly volumes extend <id> --size 10 -a your-app-db
```

A disk can't be made smaller again. If Fly says the machine needs a restart to see the new space, the
database is down while that happens.
