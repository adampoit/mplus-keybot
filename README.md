# mplus-keybot

A Discord bot that tracks Mythic+ dungeon runs for your World of Warcraft guild or friend group. Never miss a key completion again—get automatic notifications when followed characters finish dungeons.

<p align="center">
  <img src="screenshot.png" alt="Discord notification showing a completed +9 Magisters' Terrace run with roster details and dungeon image" width="500">
</p>

## What It Does

**For guilds and friend groups:**

- Use `/follow` to open a private Battle.net-authenticated character picker
- Follow or unfollow only characters returned by your Battle.net WoW profile
- Get automatic Discord notifications when followed characters complete dungeons

## Features

- **Slash command registration** (`/follow`) for Battle.net-verified character management
- **Automatic polling** of Raider.IO every 5 minutes for runs
- **SQLite storage** for followed characters and run history—no external database needed
- **React Router SSR management UI** backed by the ASP.NET Core API, with Aspire for local development
- **Lightweight**—runs anywhere .NET runs

## Quick Start

1. **Create a Discord bot** at [discord.com/developers](https://discord.com/developers) and invite it to your server
2. **Create a Battle.net application** and configure the redirect URI to match `Web:PublicBaseUrl` plus `/api/auth/blizzard/callback`
3. **Copy the example config** and add your Discord and Battle.net credentials:
    ```bash
    cp appsettings.example.json appsettings.json
    # Edit appsettings.json with your Discord token and channel name
    ```
4. **Run it**:
    ```bash
    dotnet run --project src/MPlusKeybot.AppHost
    ```

The bot will create `mplus-data.db` in the working directory.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Node.js/npm for building the React web UI
- Discord bot token (create one at [Discord Developer Portal](https://discord.com/developers/applications))
- Discord channel where the bot can post messages
- Battle.net application credentials with the `wow.profile` scope
- Public HTTPS URL for the follow management web UI

## Configuration

The bot uses standard .NET configuration. You can use `appsettings.json`, environment variables, or command-line arguments.

### Option 1: appsettings.json

Copy the example and edit:

```bash
cp appsettings.example.json appsettings.json
```

```json
{
	"Discord": {
		"Token": "your-bot-token-here",
		"Channel": "mythic-plus"
	},
	"Web": {
		"PublicBaseUrl": "https://example.com/mplus-keybot",
		"PathBase": "/mplus-keybot"
	},
	"Blizzard": {
		"ClientId": "battle-net-client-id",
		"ClientSecret": "battle-net-client-secret",
		"Region": "us"
	}
}
```

`Web:PublicBaseUrl` is used for Discord link buttons, Battle.net redirect URIs, and form redirects. If your reverse proxy forwards `/mplus-keybot` to the app, set `Web:PathBase` to `/mplus-keybot`; if it strips the prefix, leave `Web:PathBase` empty while keeping the public URL prefixed.

> ⚠️ `appsettings.json` is git-ignored to prevent accidentally committing secrets.

### Option 2: Environment Variables

```bash
export Discord__Token=your-bot-token-here
export Discord__Channel=mythic-plus
export Web__PublicBaseUrl=https://localhost:5142/mplus-keybot
export Web__PathBase=/mplus-keybot
export Blizzard__ClientId=battle-net-client-id
export Blizzard__ClientSecret=battle-net-client-secret
export Blizzard__Region=us
dotnet run --project src/MPlusKeybot.AppHost
```

### Option 3: Command Line

```bash
dotnet run --project src/MPlusKeybot.Api/MPlusKeybot.Api.csproj -- --Discord:Token=your-token --Discord:Channel=mythic-plus
```

## Local Battle.net testing without Discord

In development, you can omit `Discord:Token` and use `https://localhost:5173/mplus-keybot/api/dev/follow?discordUserId=dev-user` to create the same short-lived follow flow and complete the real Battle.net sign-in. Configure your Battle.net app with `https://localhost:5173/mplus-keybot/api/auth/blizzard/callback` as the redirect URI. The Discord/dev follow link is one-time use and expires quickly; the resulting management session lasts 24 hours.

The Aspire AppHost pins the local web endpoint to `https://localhost:5173/mplus-keybot` by default so Battle.net redirect URI registration is stable. Override the port with `Web:LocalPort` if needed, or set `AppHost:PublicBaseUrl` explicitly when testing through a tunnel or reverse proxy.

## Local web development

Run `nix develop` (or `direnv allow`) to get the SDK from `global.json` via
`nix-dotnet`, along with Node and OpenSSL. This shell is for development only;
production builds and deployment use containers.

The local topology is Aspire-orchestrated:

```text
Browser -> React Router SSR in src/MPlusKeybot.Web
  /api/** -> ASP.NET Core API in src/MPlusKeybot.Api
  /**     -> server-rendered React routes
```

Install frontend dependencies once:

```bash
cd src/MPlusKeybot.Web
npm install
```

Then run the AppHost from the repository root and open `https://localhost:5173/mplus-keybot` or the web endpoint shown in the Aspire dashboard:

```bash
dotnet restore
dotnet build
dotnet run --project src/MPlusKeybot.AppHost
```

Browser requests use same-origin API URLs. The React Router server proxies them to `API_BASE_URL`, which Aspire sets in development and the single container sets to loopback in production.

## Testing

```bash
dotnet test
```

The Playwright character-management e2e tests run when Chromium and the local frontend dependencies are installed:

```bash
dotnet build tests/MPlusKeybot.Tests/MPlusKeybot.Tests.csproj
pwsh tests/MPlusKeybot.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
npm ci --prefix src/MPlusKeybot.Web
dotnet test --filter CharacterManagementE2ETests
```

Aspire starts the browser-test stack, including the fake Battle.net service and
an API with a temporary SQLite database. CI also launches the exact single image
it will publish and checks server-rendered HTML, the API through the frontend, and direct navigation to the character picker.

## Self-host with Docker

Create a `.env` file with your own credentials and public HTTPS URL. Keep it out
of version control and protect it with `chmod 600 .env`:

```dotenv
Discord__Token=your-bot-token-here
Discord__Channel=mythic-plus
Web__PublicBaseUrl=https://example.com/mplus-keybot
Web__PathBase=/mplus-keybot
Blizzard__ClientId=battle-net-client-id
Blizzard__ClientSecret=battle-net-client-secret
Blizzard__Region=us
```

Run the published image:

```bash
docker run -d --name mplus-keybot --restart unless-stopped \
  --env-file .env \
  --mount source=mplus-keybot-data,target=/data \
  --publish 127.0.0.1:8083:8083 \
  ghcr.io/adampoit/mplus-keybot:stable
```

Point your HTTPS reverse proxy at `127.0.0.1:8083` without stripping
`/mplus-keybot`. Register your own public URL plus `/api/auth/blizzard/callback`
with Battle.net (for example, `https://example.com/mplus-keybot/api/auth/blizzard/callback`).
The Node SSR server handles public requests and proxies API calls to ASP.NET Core
inside the container. The SQLite database and ASP.NET key ring live under `/data`.
Back up that volume and reuse it when upgrading. Rolling back the image does not
undo SQLite migrations.

CI publishes the tested image under its commit SHA and advances `:stable` after a
successful build. Use a digest instead of `:stable` if you want to pin a release.

To build from a checkout instead, run `docker compose up -d --build` from the
repository root. The default image serves `/mplus-keybot`. For a different path,
build with `--build-arg BASE_PATH=/your-prefix` and match `Web__PathBase` and the
path in `Web__PublicBaseUrl`.

## License

MIT
