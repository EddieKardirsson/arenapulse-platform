# CLAUDE.md — ArenaPulse Platform Rules & Guardrails

## 1. Project & Monorepo Architecture
`arenapulse-platform` is the web and API monorepo for **ArenaPulse**, a 2D top-down arena survival ("bullet-heaven") game with persistent meta-progression. (The Unity 6.3 LTS game project lives in a separate `arenapulse-unity` repository and exports WebGL builds into `frontend/public/game/`.)

- **`/backend`**: ASP.NET Core 10 Web API (`ArenaPulse.Api`) and xUnit test suite (`ArenaPulse.Tests`), organized into `Common/`, `Data/`, `Endpoints/`, and `Services/`. Deployed via Docker to Render.
- **`/frontend`**: Next.js 16.5 (App Router), React 19, TypeScript (`strict: true`), Tailwind CSS v4, managed with **Bun** (`bun.lock`). Deployed to Vercel.
- **`/docs`**: System contracts and integration specifications (including `docs/game-bridge-contract.md`).
- **`/.github/workflows/ci.yml`**: GitHub Actions CI running backend build/tests and frontend lint, typecheck, and production build on `development` and `master`.
- **`/docker-compose.yml`**: Local PostgreSQL 18 container (`arenapulse-postgres` on port `5432`).

---

## 2. Git & Release Workflow
- **Branches:** `development` is the active integration branch; `master` is the production release branch (auto-deploys to Render and Vercel). Never commit directly to `master` and never delete `development`.
- **Conventional Commits:** Prefix every commit with a scoped type: `feat(backend):`, `feat(frontend):`, `fix(backend):`, `fix(frontend):`, `test(backend):`, `docs:`, or `ci(github):`.

---

## 3. Token & Context Efficiency Rules
- **Targeted File Reads:** Inspect only files directly relevant to the current task. Never scan `bin/`, `obj/`, `node_modules/`, `.next/`, or `frontend/public/game/`.
- **Surgical Edits:** Modify only the specific methods, classes, or components required. Do not rewrite or reformat untouched sections of a file.
- **Concise Communication:** Keep explanations brief and technical. Summarize *what* changed and *why* in bullet points.

---

## 4. Execution & Safety Guardrails
- **Plan Before Multi-File Edits:** For any task touching **3 or more files**, present a concise bulleted plan (files to create/modify + key changes) and wait for explicit user approval before editing.
- **Ask Before Running Commands:** Never run package installations (`dotnet add`, `bun add`), EF Core migrations (`dotnet ef`), file deletions, or Git history-altering commands without explicit approval.
- **Verify Before Finishing:** Run the relevant verification checks (`dotnet build --configuration Release` and `dotnet test` in `backend/`, or `bun run lint` and `bunx tsc --noEmit` in `frontend/`) before concluding a task.

---

## 5. Backend Rules: .NET 10 & PostgreSQL 18 (`backend/`)
- **C# Idioms:** Use file-scoped namespaces, primary constructors where appropriate, pattern matching, and `record` types for immutable request/response DTOs.
- **Async & Cancellation:** Enforce `async`/`await` end-to-end with `CancellationToken` propagation on all endpoints and EF Core database calls.
- **Minimal API Structure:** Keep endpoint handlers in `Endpoints/` thin—chain `.WithName(...)` and `.WithTags(...)` for OpenAPI documentation, and delegate business rules and calculations to classes in `Services/`.
- **Security & Game Integrity:** Use JWT Bearer authentication (`Microsoft.AspNetCore.Authentication.JwtBearer`) and BCrypt password hashing. Validate all `RunResultPayload` submissions server-side (duration, kills, coins, and score bounds) before persisting rewards.
- **Testing:** Add xUnit tests in `ArenaPulse.Tests` covering happy paths, edge cases, and invalid payloads whenever adding service or endpoint logic.

---

## 6. Frontend Rules: Next.js 16.5 & TypeScript (`frontend/`)
- **Package Manager:** Always use **Bun** (`bun install`, `bun run dev`, `bun run lint`, `bun run build`). Never generate `package-lock.json` or `yarn.lock`.
- **Strict TypeScript:** Never use `any`. Keep frontend TypeScript interfaces synchronized with backend DTOs and `docs/game-bridge-contract.md`.
- **Accessibility & UI:** Follow WCAG AA contrast ratios, semantic HTML landmarks, and visible keyboard focus states across all hub, armory, and game wrapper views.

---

## 7. Definition of Done
Before concluding any task, verify:
1. All modified files build with zero compilation or lint errors.
2. Existing tests pass and new tests cover added business logic.
3. A concise file-by-file summary of changes is provided for IDE review.