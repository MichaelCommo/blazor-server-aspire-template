# App Template

A ready-made starting point for your own web app. The sign-in page, user accounts and database are
already built and working together, so you can skip the setup and start on your idea.

It's a .NET 10 Blazor Server app with a PostgreSQL database, run locally by Aspire. If you already work
with those, skip to the [developer guide](docs/developer-guide.md).

This guide takes you from nothing to an app running on your own computer. You don't need to know
how to code to follow it.

![The app's Users page, with a form to add someone and a list of people](docs/images/users-page.jpg)

**What's already in it**

- A sign-in page
- A page where you add and remove people, and choose who is an admin
- A page where people change their own password
- A database, so everything is still there when you come back
- A background worker, for jobs that run on their own, such as a nightly report
- A layout that works on phones and computers

## Step 1: Install three programs

| Program | What it does |
|---|---|
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | Runs the app |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | Runs the database |
| [Git](https://git-scm.com/downloads) | Downloads the code |

On the .NET page, choose an installer under **SDK**, not **Runtime**. On a Mac, choose **Arm64** if
it has an Apple chip (M1 or newer), or **x64** if it has an Intel one.

Then open Docker Desktop and leave it running.

## Step 2: Open a terminal

A terminal is a window where you type commands instead of clicking.

- **Mac:** press `Command` + `Space`, type `Terminal`, and press `Return`.
- **Windows:** open the Start menu, type `PowerShell`, and press `Enter`.

For each command below, copy it, paste it into the terminal, and press `Return` or `Enter`. Wait for
one to finish before you start the next.

## Step 3: Download the app

This copies the app to your computer, into a new folder:

```bash
git clone https://github.com/MichaelCommo/blazor-server-aspire-template.git
```

This moves the terminal into that folder:

```bash
cd blazor-server-aspire-template
```

## Step 4: Start it

```bash
dotnet run --project Project.AppHost
```

The first start can take several minutes, because it downloads the database and a few tools. Your
computer may ask for your password, to trust the app's security certificate.

It's ready when you see `Press CTRL+C to stop the AppHost and exit`. Leave the terminal open: closing
it stops the app.

> A page called the Aspire dashboard may open in your browser. It shows what the app is doing behind
> the scenes. You can ignore it for now.

## Step 5: Sign in

Open **http://localhost:5187** in your browser and sign in with:

| Email | Password |
|---|---|
| `test@local.com` | `Password1` |

`localhost` means "this computer". Only you can see the app, and this sign-in is just for trying it
here.

**That's it, your app is running.** Have a look around:

- **Home** shows who is signed in, whether the database is connected, and when the example background
  job last ran.
- **Users** is where you add and remove people.
- **The round button** at the top right is where you change your password or sign out.

## Stopping and starting again

To stop the app, click on the terminal and press `Ctrl` + `C`.

To start it again:

1. Open Docker Desktop.
2. Open a terminal and move into the folder: `cd blazor-server-aspire-template`
3. Run `dotnet run --project Project.AppHost`

Everything you added is still there.

## Make it yours

Three quick changes make it look like your own. You'll need a text editor; [Visual Studio
Code](https://code.visualstudio.com/) is a good free one. Open the whole folder in it.

1. **Name:** choose **Edit > Replace in Files**, and replace `App Template` with your app's name.
   Leave out `@` and `<`, which mean something else in the app's pages.
2. **Colors:** open `Project.Web/wwwroot/app.css`, search for `--app-brand`, and change the three
   colors you find there. A [color picker](https://developer.mozilla.org/en-US/docs/Web/CSS/CSS_colors/Color_picker_tool)
   gives you codes like `#052767`.
3. **Icon:** the small picture on the browser tab is `Project.Web/wwwroot/favicon.png`. Replace it
   with a square PNG of your own, with the same file name.

Save your changes, then stop the app and start it again to see them.

## If something goes wrong

| What you see | What to do |
|---|---|
| `command not found` or `not recognized` | Close the terminal and open a new one. If it still happens, repeat step 1 for the program it names. |
| `A compatible .NET SDK was not found` | Install the .NET 10 SDK from step 1. If you have it already, get the latest version. |
| `The provided file path does not exist` | The terminal is in the wrong folder. Run the `cd` command from step 3. |
| The page doesn't open | Check that Docker Desktop is running, then stop the app and start it again. |
| `Invalid email or password` | Type the password exactly, with a capital P. After five wrong tries, wait five minutes. |
| You changed the password and forgot it | [Start fresh](#starting-fresh). |

### Starting fresh

This erases everyone and everything you added to the app on this computer.

1. Stop the app.
2. In Docker Desktop, open **Volumes** and delete the one whose name starts with `project.apphost`.
3. Start the app again, and sign in with the email and password from step 5.

## What's next

- **[Developer guide](docs/developer-guide.md):** how the app works, and how to add pages, data and background jobs.
- **[Putting it online](docs/deploying.md):** how to put your app on the internet.
- **[Claude Code](https://claude.com/claude-code):** open this folder in it and describe what you want
  to change. The project already includes notes that tell Claude how the app works.

## License

[MIT](LICENSE): you're free to use this, change it, and build on it.
