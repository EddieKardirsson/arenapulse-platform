# ArenaPulse

A browser-first 2D top-down arena survival ("bullet-heaven") game with persistent meta-progression, built as a degree project (*Examensarbete*). Survive a 3-minute auto-fire run, earn coins, unlock new weapons and perks, and compete on standard and Daily Challenge leaderboards.

This repository, `arenapulse-platform`, holds the web frontend and API. The game itself is developed in [`arenapulse-unity`](https://github.com/EddieKardirsson/arenapulse-unity).

**[Play the live demo](https://arenapulse-platform.vercel.app)** · **[API health check](https://arenapulse-api.onrender.com/api/health)**

> [!NOTE]
> The API runs on Render's free tier, so it can be slow to answer after a period of inactivity (cold start) and is occasionally unavailable. Open the [health check](https://arenapulse-api.onrender.com/api/health) first to wake it. If you only want to try the game, **Guest Mode** ([`/play?mode=guest`](https://arenapulse-platform.vercel.app/play?mode=guest)) makes no backend API calls and stays playable while the API is asleep or down.

---

## Contents

- [Key features](#key-features)
- [Screenshots](#screenshots)
- [Architecture and tech stack](#architecture-and-tech-stack)
- [Repository structure](#repository-structure)
- [API overview](#api-overview)
- [Local development](#local-development)
- [Tests and CI](#tests-and-ci)
- [Benchmarks, accessibility and known limitations](#benchmarks-accessibility-and-known-limitations)
- [Documentation and license](#documentation-and-license)

---

## Key features

- **Account progression.** Registration and login with JWT authentication. Coins, run statistics and unlocks persist on the server.
- **Armory loadout.** Spend coins to unlock weapons and perks, then equip one weapon and up to two perks for the next run.
- **Leaderboards.** A standard all-time board and a Daily Challenge board. The server issues one seed per UTC day, and the board resets at 00:00 UTC.
- **Server-side run validation.** Every run is opened by the server and can be completed only once. Duration, kills, coins, score, level and weapon ownership are checked before any reward is saved.
- **Unranked Guest Mode.** Play without an account, with zero `/api/` traffic from the game route. The landing page does call `GET /api/health`, only to show server and database status.
- **Privacy-minded sign-up.** The registration form encourages a fictional test email, since no verification email is sent.

**Why guest results are not carried over:** a guest run has no server-issued run session, so the server has nothing to validate the client's telemetry against. Guest coins and scores are therefore never transferred to an account, and the call to action reads *"Create Account for Future Runs"*.

---

## Screenshots

| Landing page | Gameplay (Guest Mode) |
| :---: | :---: |
| ![Landing page with account, guest and sign-in actions and API status](docs/report-assets/screenshots/ui-landingpage.png) | ![Arena gameplay with health, timer, kill and score HUD and a controls strip](docs/report-assets/screenshots/ui-playmode.png) |
| **Player hub** | **Armory** |
| ![Player hub with statistics, active loadout and Daily Challenge card](docs/report-assets/screenshots/ui-hub.png) | ![Armory with equipped and locked weapons and perks](docs/report-assets/screenshots/ui-armory.png) |
| **Leaderboard** | **Registration** |
| ![Leaderboard with Standard and Daily tabs](docs/report-assets/screenshots/ui-leaderboard.png) | ![Registration form with a hint to use a fictional email](docs/report-assets/screenshots/ui-register.png) |

**Controls:** `WASD` / arrows / left stick to move · `P` / `Esc` / `Start` to pause · `1`–`3` / `A` to pick an upgrade · `Tab` to leave the game canvas.

---

## Architecture and tech stack

```mermaid
flowchart LR
    subgraph Browser
        UI["Next.js UI<br/>(React)"]
        Game["Unity WebGL<br/>(canvas)"]
        UI <-->|"JSON game bridge"| Game
    end
    Vercel["Vercel<br/>Next.js app + /game/ assets"]
    API["Render<br/>ASP.NET Core API (Docker)"]
    DB[("Neon<br/>PostgreSQL 18")]

    Vercel -->|"pages and .unityweb files"| Browser
    UI -->|"HTTPS / JSON, JWT"| API
    API -->|"EF Core"| DB
```

| Layer | Technology |
| :--- | :--- |
| Frontend | Next.js 16.5 (App Router), React 19, TypeScript (strict), Tailwind CSS 4, `react-unity-webgl` 10, Bun 1.4.2 |
| Backend | ASP.NET Core 10 Minimal API, EF Core 10 with Npgsql, JWT Bearer (HS256), BCrypt |
| Database | PostgreSQL 18 (Docker Compose locally, Neon in production) |
| Game | Unity 6.3 LTS WebGL build (`v0.1.4`) |
| Testing | xUnit, Vitest 5, React Testing Library |
| Hosting | Vercel (frontend), Render (API) |

### Game bridge

React and Unity exchange camelCase JSON in both directions:

- **Web → Unity:** `sendMessage("GameBridge", "InitializeRun", …)` delivers the run session, loadout and, for Daily Challenges, the seed.
- **Unity → Web:** a `.jslib` plugin raises browser events when Unity is ready, when a run completes and when the player restarts.
- **Recovery:** a signed-in player's unsubmitted result is kept in `sessionStorage`, so it can be retried if the API is still waking up.

The full payload reference is in [`docs/game-bridge-contract.md`](docs/game-bridge-contract.md).

### WebGL delivery

[`frontend/vercel.json`](frontend/vercel.json) sets `Content-Encoding: br` and an explicit `Content-Type` for the three `.unityweb` files, so the browser can decompress them natively:

| File | `Content-Type` |
| :--- | :--- |
| `game.wasm.unityweb` | `application/wasm` |
| `game.framework.js.unityweb` | `application/javascript; charset=utf-8` |
| `game.data.unityweb` | `application/octet-stream` |

This was verified on the `development` Vercel preview deployment, with no Unity `Content-Encoding` console warnings ([capture](docs/report-assets/screenshots/application-unitycache-brotli-fix.png)). It applies to production once `development` is merged into `master`.

---

## Repository structure

```text
arenapulse-platform/
├── .github/workflows/ci.yaml    # CI for backend and frontend
├── backend/
│   ├── ArenaPulse.Api/          # Common, Contracts, Data, Endpoints, Services
│   ├── ArenaPulse.Tests/        # xUnit test suite
│   ├── backend.slnx
│   └── Dockerfile
├── docs/
│   ├── game-bridge-contract.md
│   └── report-assets/           # Benchmark, accessibility audit, CI summary, screenshots
├── frontend/
│   ├── public/game/             # Prebuilt Unity WebGL build
│   ├── src/                     # app, components, context, lib, types, test
│   └── vercel.json
├── .env.example
├── docker-compose.yaml          # Local PostgreSQL 18
└── LICENSE.md
```

---

## API overview

| Method | Route | Auth | Purpose |
| :--- | :--- | :--- | :--- |
| `GET` | `/` | Public | Plain greeting |
| `GET` | `/api/health` | Public | API and database status (`200` or `503`) |
| `POST` | `/api/auth/register` | Public | Create an account |
| `POST` | `/api/auth/login` | Public | Sign in and receive a JWT |
| `GET` | `/api/daily-challenge` | Public | Today's seed and next reset time |
| `GET` | `/api/leaderboard` | Public | Top runs (`limit`, `mode`, `date`) |
| `GET` | `/api/profile` | JWT | Player profile, statistics and loadout |
| `GET` | `/api/armory` | JWT | Item catalog and unlock state |
| `POST` | `/api/armory/unlock` | JWT | Unlock an item with coins |
| `PUT` | `/api/armory/equip` | JWT | Save the equipped loadout |
| `POST` | `/api/runs/start` | JWT | Open a `standard` or `daily` run session |
| `POST` | `/api/runs/complete` | JWT | Validate a run result and award rewards |

In the Development environment the API also serves an OpenAPI document.

---

## Local development

The repository includes a prebuilt Unity WebGL bundle, so **you do not need Unity** to run the project.

### Prerequisites

- [Docker](https://www.docker.com/) with Docker Compose
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Bun](https://bun.sh/) 1.4.2
- [Node.js](https://nodejs.org/) 24 (used in CI; Vitest requires `^22.12`, `^24` or `>=26`)
- The EF Core CLI:

```powershell
dotnet tool install --global dotnet-ef
```

### 1. Clone and start the database

```powershell
git clone https://github.com/EddieKardirsson/arenapulse-platform.git
```

```powershell
cd arenapulse-platform
```

```powershell
docker compose up -d
```

Docker Compose has local-only defaults. To change them, copy [`.env.example`](.env.example) to `.env` before starting the container.

### 2. Configure the API

The API **does not read `.env`** (only Docker Compose does). Create `backend/ArenaPulse.Api/appsettings.Development.json`, which is gitignored:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=<db-name>;Username=<db-user>;Password=<db-password>"
  },
  "Jwt": {
    "Key": "<random-secret-of-at-least-32-characters>"
  }
}
```

Use the database values from your `.env`, or the defaults shown in `.env.example`. Environment variables work too.

### 3. Create the schema and run the API

Migrations are **not** applied automatically. From `backend/`:

```powershell
dotnet ef database update --project ArenaPulse.Api
```

```powershell
dotnet run --project ArenaPulse.Api --launch-profile http
```

The API listens on `http://localhost:5283` and seeds the item catalog at startup once the tables exist.

### 4. Run the frontend

In a second terminal, from `frontend/`:

```powershell
bun install
```

```powershell
bun run dev
```

Open `http://localhost:3000`.

### Environment variables

| Variable | Used by | Required | Example / default |
| :--- | :--- | :--- | :--- |
| `POSTGRES_USER` | Docker Compose | No | `<db-user>` (default in `.env.example`) |
| `POSTGRES_PASSWORD` | Docker Compose | No | `<db-password>` (default in `.env.example`) |
| `POSTGRES_DB` | Docker Compose | No | `<db-name>` (default in `.env.example`) |
| `POSTGRES_PORT` | Docker Compose | No | `5432` |
| `ConnectionStrings__DefaultConnection` | API | Yes | `Host=…;Database=…;Username=…;Password=<db-password>` (`postgres://` URLs also work) |
| `Jwt__Key` | API | Yes | `<random-secret-of-at-least-32-characters>` |
| `ALLOWED_ORIGINS` | API | In production | Comma-separated; defaults to `http://localhost:3000` |
| `NEXT_PUBLIC_API_URL` | Frontend | In production | Defaults to `http://localhost:5283` |

---

## Tests and CI

### Backend: 272 xUnit tests

The tests use SQLite and loopback connections, so they need neither Docker nor PostgreSQL. From `backend/`:

```powershell
dotnet build --configuration Release
```

```powershell
dotnet test --configuration Release
```

### Frontend: 188 Vitest tests

From `frontend/`:

```powershell
bun run test
```

> [!WARNING]
> Use `bun run test`, not bare `bun test`. The bare command starts Bun's own test runner instead of Vitest.

The other frontend checks:

```powershell
bun run lint
```

```powershell
bunx tsc --noEmit
```

```powershell
bun run build
```

### Continuous integration

[`ci.yaml`](.github/workflows/ci.yaml) runs on pushes and pull requests to `development` and `master`:

- **Backend:** restore, Release build and tests on .NET 10.
- **Frontend:** frozen-lockfile install, lint, type check, tests and production build on Node 24.

`development` is the integration branch and `master` is the production branch, which deploys to Vercel and Render.

---

## Benchmarks, accessibility and known limitations

### Performance baseline

Measured on 2026-12-18 against production in Guest Mode, **before** the Brotli header change. Full method and results are in [`benchmark.md`](docs/report-assets/benchmark.md).

| Metric | Result |
| :--- | :--- |
| `/game/` transfer size | about 13.0 MB |
| Cold load (Fast 4G, 4× CPU slowdown) | 24.67 s |
| Warm load (same throttling) | 4.92 s |
| Frame rate, unthrottled | 60 FPS |
| Frame rate, throttled (steady / boss wave) | 58 / 56 FPS |

### Accessibility

Lighthouse Accessibility scored **100/100 on the six audited routes**: `/`, `/register`, `/play?mode=guest`, `/hub`, `/armory` and `/leaderboard`. `/login` was not part of that audit.

The work behind the score includes a skip link, per-route page titles, an accessible name and description on the game canvas, a visible controls strip, and a fix that lets `Tab` leave the Unity canvas (WCAG 2.1.2, No Keyboard Trap). See [`accessibility-audit.md`](docs/report-assets/accessibility-audit.md).

### Known limitations

- **The game canvas is not screen-reader accessible.** The HUD, upgrade cards and pause menu are rendered inside Unity, so assistive technology cannot read them.
- **Low-spec performance is simulated.** The throttled figures come from browser CPU and network throttling on a desktop PC, not from a physical low-spec laptop.
- **The WebGL route has a lower Lighthouse Performance score** (73, compared with 100 on the other audited routes), mainly the cost of loading Unity.
- **Free-tier hosting.** The API can be slow to wake or temporarily unavailable.

---

## Documentation and license

- [`arenapulse-unity`](https://github.com/EddieKardirsson/arenapulse-unity): the Unity game project
- [Game bridge contract](docs/game-bridge-contract.md)
- [Benchmark](docs/report-assets/benchmark.md)
- [Accessibility audit](docs/report-assets/accessibility-audit.md)
- [CI and test summary](docs/report-assets/ci-test-summary.md)

Released under the [MIT License](LICENSE.md), © 2026 EddieKardirsson.
