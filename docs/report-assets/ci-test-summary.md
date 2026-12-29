# ArenaPulse — Sprint 5 Automated Test & CI Summary (EX-25 / EX-106)

- **Workflow:** `.github/workflows/ci.yaml` (runs on push & PR to `development` and `master`)
- **Backend Job:** `dotnet restore`, `dotnet build -c Release --no-restore`, `dotnet test -c Release --no-build --verbosity normal` (.NET 10, SQLite loopback harness — zero Docker/Postgres dependency)
- **Frontend Job:** `actions/setup-node@v6` (Node 24), `oven-sh/setup-bun@v2` (`bun@1.4.2`), `bun install --frozen-lockfile`, lint, `bunx tsc --noEmit`, `bun run test` (Vitest 5 — never bare `bun test`), `bun run build`
- **CI Status:** Green on GitHub Actions (`EX-105` run timings: Backend `57s`, Frontend `20s` — *[update with final `master` run duration if needed]*)

## Backend xUnit Suite (`backend/ArenaPulse.Tests`) — 272 / 272 Passed

| Test Class | Tests |
| --- | --- |
| `ApiSecurityTests` | 24 |
| `ArmoryEndpointTests` | 16 |
| `AuthEndpointTests` | 20 |
| `AuthServiceTests` | 34 |
| `DailyChallengeTests` | 6 |
| `DatabaseSeederTests` | 2 |
| `JwtOptionsTests` | 12 |
| `LeaderboardEndpointTests` | 27 |
| `LeaderboardTests` | 14 |
| `PlayerServiceTests` | 29 |
| `RunCompleteEndpointTests` | 35 |
| `RunEndpointTests` | 17 |
| `RunServiceTests` | 35 |
| `Unit.SmokeTests` | 1 |
| **Total** | **272** |

## Frontend Vitest Suite (`frontend/`) — 188 / 188 Passed

| Test File | Tests |
| --- | --- |
| `types/game-bridge.test.ts` | 39 |
| `lib/format.test.ts` | 27 |
| `lib/runApi.test.ts` | 81 |
| `components/LeaderboardTable.test.tsx` | 11 |
| `components/game/RunSummaryOverlay.test.tsx` | 28 |
| `components/SkipLink.test.tsx` | 2 |
| **Total (6 files)** | **188** |

## Minor API Behaviors Noted (Left Unchanged)
- `?mode=` (present but empty string) returns `400`; only an omitted `mode` defaults to `standard`.
- Omitting `equip` in the armory equip JSON body binds to `false` (unequips).
- An 8-character all-spaces password passes the current length rule.