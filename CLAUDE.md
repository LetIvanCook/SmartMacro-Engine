# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

The working rules (Git flow, plan-then-confirm, secrets, required checks, session walkthrough) live in `AGENTS.md`, written in Vietnamese and imported here:

@AGENTS.md

## Project skills

Besides the general skills in `.agents/skills/` (`tdd`, `code-review`, `diagnosing-bugs`, ...), three skills encode this repo's own procedures. Use them whenever they apply:

- `ef-migration`: any change to `Models/` or `SmartMacroDbContext.cs` (migration, checks, Azure SQL script).
- `frontend-feature`: a new screen, panel or form in `SmartMacro.Web`.
- `session-walkthrough`: the end-of-session report required by `AGENTS.md` §12, at the end of every session.

## Commands

Run from the repo root unless noted.

```bash
dotnet tool restore                                        # local dotnet-ef
dotnet build SmartMacroEngine.slnx --configuration Release
dotnet test  SmartMacroEngine.slnx --configuration Release
dotnet test SmartMacro.Tests --filter "FullyQualifiedName~MealLogServiceTests"      # one class
dotnet test SmartMacro.Tests --filter "FullyQualifiedName~<TestMethodName>"         # one test
dotnet run --project SmartMacro.Api                        # http://localhost:5000, Swagger at /swagger

# EF Core
dotnet tool run dotnet-ef migrations add <Name> --project SmartMacro.Api --startup-project SmartMacro.Api
dotnet tool run dotnet-ef migrations has-pending-model-changes --project SmartMacro.Api --startup-project SmartMacro.Api
```

`dotnet run` calls `Database.Migrate()` at startup against SQL Server (`Program.cs`), so starting the API applies pending migrations to the configured database. Given the `database update` restriction in `AGENTS.md`, get confirmation before running it with an unapplied migration.

Frontend, in `SmartMacro.Web/`:

```bash
npm run dev          # port 5173 (strictPort)
npm run lint         # oxlint
npx tsc -b --noEmit
npm run build
```

There is no frontend test runner yet (no `test` script).

Playwright browser, only needed for AI Research: `pwsh SmartMacro.Api/bin/Debug/net10.0/playwright.ps1 install chromium`

## Backend architecture

`SmartMacro.Api` is one layered project: `Controllers` → `Services` (contracts in `Interfaces/`) → `Models/SmartMacroDbContext`. AutoMapper config is in `Profiles/`; all DI registration is in `Program.cs`.

- **Current user**: controllers read `ClaimTypes.NameIdentifier` from the JWT and pass `userId` into services, which filter by it. Another user's resource returns 404 (see `MealLogService`). `UsersController` `{id}` routes and `GET /api/dashboard/{userId}/dashboard` are exceptions that take the ID from the URL with no ownership check; don't copy that pattern.
- **Errors**: services throw the types in `Exceptions/`, and `Middleware/GlobalExceptionHandler` maps them to `ProblemDetails`. A new exception type needs a case there, otherwise it becomes a 500.
- **Optimization**: `OptimizationService` loads the `DailyTarget` and in-stock inventory, then calls `IMacroOptimizationEngine`. `MacroOptimizationEngine` is a GLOP LP with grams per food as variables (bounded by stock), protein/carbs/fat held within ±5% of target, minimizing absolute kcal deviation. It takes DTOs and has no EF dependency. The service derives `SolverStatus` by searching the engine's message for `"OPTIMAL"`, so changing those strings changes the API output. Native OR-Tools load failures throw `SolverUnavailableException` (503) and must not be reported as infeasible.
- **Meal log**: stores a macro snapshot at write time and recalculates it only when `ConsumedGrams` changes.
- **AI Competitor Research** (side module, off by default through `Research:Enabled`): `TargetUrlValidator` (SSRF guard) → `PlaywrightPageContentFetcher` → `CompetitorResearchService` → `ClaudeService` (typed `HttpClient` with a retry pipeline). `CompetitorResearchBackgroundService` is a singleton that is also exposed as hosted service and `ICompetitorResearchScheduler`; report history is in memory only.
- **Schema and triggers**: `SmartMacroDbContext` declares SQL triggers with `HasTrigger`, but no migration creates them. Do not assume a database built from migrations has them.

## Tests

Service tests sit at the root of `SmartMacro.Tests`, HTTP tests in `IntegrationTests/`. `CustomWebApplicationFactory` swaps SQL Server for in-memory SQLite (`EnsureCreated`, so migrations are not exercised) and injects the JWT and CORS settings. Add any other configuration a test needs inside the test.

## Frontend

`@/` aliases `src/`. `api/client.ts` is the shared Axios instance: it attaches the token from `stores/auth.store.ts` and, on 401, refreshes once while queueing concurrent requests. The base URL comes from `VITE_API_BASE_URL`. Feature UI goes under `components/<feature>/` (`components/meals/` is the existing example), with matching `api/*.api.ts` and `types/*.types.ts`.

## CI

`.github/workflows/dotnet-ci.yml` runs build, the pending-model-changes guard and tests, plus a separate `Frontend` job and a Conventional Commits check on the PR title. The job named `Build & Test (.NET 8)` actually runs .NET 10; keep the name because branch protection requires it.

## Stale docs

`README.md` and `CONTRIBUTING.md` lag behind the code (README lists only part of the API surface and structure; `CONTRIBUTING.md` shows `git add .` and permits force-push on `develop`). `AGENTS.md` wins on process; the code wins on behaviour. `docs/status/PROJECT_STATUS.md` holds only the current state and open backlog; the pre-2026-12-11 version (old survey plus per-task "Cập nhật" entries) is in `docs/status/archive/`.
