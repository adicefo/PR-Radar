# CLAUDE.md

Guidance for Claude Code when working in this repository.

## Project overview

PR Radar scores open GitHub pull requests for risk and staleness and shows them ranked in a dashboard. Each score comes with plain-language reasons. See `README.md` for the product description.

## Tech stack

- **Backend:** ASP.NET Core minimal API (.NET 9), EF Core with Postgresql, Octokit.NET, `BackgroundService` for sync, xUnit
- **Frontend:** React 19 + TypeScript (Vite), TanStack Query, Tailwind CSS + shadcn/ui, Recharts

## Repository layout

```text
src/PrRadar.Api/     Minimal API, GitHub OAuth, endpoints, background sync
src/PrRadar.Core/    Scoring engine and domain models. Pure, no external dependencies
src/PrRadar.Data/    EF Core DbContext, entities, migrations
tests/PrRadar.Tests/ xUnit tests
web/                 React + Vite frontend
```

## Commands

```bash
# Local database (PostgreSQL 17 in Docker)
docker compose up -d

# Backend
dotnet build
dotnet test
dotnet run --project src/PrRadar.Api
dotnet run --project src/PrRadar.Api --launch-profile demo   # made-up GitHub data, own database
dotnet ef migrations add <Name> --project src/PrRadar.Data --startup-project src/PrRadar.Api
dotnet ef database update --project src/PrRadar.Data --startup-project src/PrRadar.Api

# Frontend (run from web/)
npm install
npm run dev
npm run build
npm run lint
npm run typecheck

# Whole app in one container on http://localhost:8080 (needs GITHUB_CLIENT_ID/SECRET in .env)
docker compose --profile app up -d --build
```

Run `dotnet test` and `npm run lint && npm run typecheck` before declaring a task done. The `/verify` skill runs all of it, the way CI does.

## Architecture rules

- **`PrRadar.Core` must stay dependency-free.** No EF Core, Octokit, HTTP or I/O. Scoring is pure functions: input in, `ScoreResult` out. Do not add package references to this project.
- Dependencies point inward: `Api` → `Data` → `Core`. `Core` never references the others.
- Every scoring signal returns both **points** and a **human-readable reason**. Never add a signal that contributes points without a reason string.
- Scoring weights and risky-file patterns are user-configurable and stored in the database. Do not hardcode them in the scoring logic; pass them in as options.
- Endpoints live in the API project, grouped by feature using `MapGroup` and extension methods (for example `MapRepoEndpoints`). Keep `Program.cs` thin.
- Use DTOs for API responses. Do not return EF entities directly.
- Fetch from GitHub in the background sync service and cache in PostgreSQL. Request handlers read from the database and should not call GitHub on every request, except for the manual sync endpoint and `GET /api/repos` (the repo picker list, which is per user and cached in memory for 2 minutes).
- All GitHub calls go through `IGitHubApi` (`src/PrRadar.Api/GitHub/`). In demo mode (`DemoGitHub:Enabled`, Development only, own database) `DemoGitHubApi` serves made-up data from `DemoGitHubScenario` instead; add a case there when a feature needs one to try by hand.
- The guest demo (`GuestDemo:Enabled`, any environment, shared database; `src/PrRadar.Api/GuestDemo/`) gives visitors short-lived guest users (`User.IsGuest`) whose stored token is `DemoGitHubApi.AccessToken`. `GuestDemoGitHubApi` routes calls by token: that one to the demo data, every other to GitHub. Keep every demo id negative (GitHub's are positive) so demo rows never match real ones. Only delete users with `IsGuest` set. Only `OctokitGitHubApi` references Octokit, and it converts Octokit errors to `GitHubUnauthorizedException`, `GitHubRateLimitException`, `GitHubNotFoundException` or `GitHubUnavailableException`. A 404 on a repository during sync means that user lost access: their `TrackedRepositoryUsers` link is removed.
- Resolved review threads, hidden comments and "repositories I review in" exist only in GitHub's GraphQL API. Those queries live in `GitHubGraphQlQueries`, still behind `IGitHubApi`. GraphQL reports errors with HTTP 200, and a failure or 404 there must never stop a sync or remove a user's link.
- Request handlers only return PR data for repositories the user is linked to in `TrackedRepositoryUsers`, and answer `404` otherwise (the same as for a missing id). Every query that returns or counts a user's pull requests must go through `PullRequestVisibility.For(userId)`: users with `ReviewerOnly` links see only the PRs they review. Scores are computed when read, with the user's settings from `ScoringSettingsService`, never stored.
- In the Docker image the API serves the built frontend from `wwwroot` (`Web/WebAppExtensions.cs`), so app and API share one origin. Unknown `/api/*` paths must stay `404`, never `index.html`. In development Vite serves the frontend and proxies `/api`.
- Hosted on Render (`render.yaml`) with the database on Neon. Render ends TLS at its proxy, so it sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Without it, the GitHub callback URL is `http` and the sign-in cookie is not `Secure`. Never set it in the Dockerfile, where it would trust forwarded headers from any client. Two pipelines: `.github/workflows/ci.yml` builds and tests (pull requests and pushes to `main`); `render.yaml` deploys, with `autoDeployTrigger: checksPass` so Render deploys only after CI passes. Do not add a separate deploy workflow. The live app is `https://pr-radar-8kn6.onrender.com`.
- Migrations run on startup only when `Database:MigrateOnStartup` is on (the Docker image sets it). Locally, use `dotnet ef database update`.
- Get a user's GitHub token only through `IUserTokenStore`. Tokens are encrypted with Data Protection (`GitHubTokenProtector`); the keys are stored in the `DataProtectionKeys` table.

## C# conventions

- Nullable reference types enabled. Fix warnings; do not suppress them.
- Use `async`/`await` end to end, pass `CancellationToken` through, and never block with `.Result` or `.Wait()`.
- Prefer `record` types for DTOs and immutable models.
- Use dependency injection and the options pattern (`IOptions<T>`) for configuration.
- File-scoped namespaces. One public type per file, named after the file.
- Log with `ILogger<T>` and structured templates. Never log tokens or secrets.

## Frontend conventions

- TypeScript strict mode. No `any`; use `unknown` and narrow.
- Function components and hooks only.
- Server state goes through TanStack Query. Do not copy API data into local state or a global store.
- Keep one API client module (`web/src/lib/api.ts`) with typed functions. Components do not call `fetch` directly.
- Use shadcn/ui components and Tailwind utility classes. Do not add another UI library.
- Every data view needs loading, empty and error states.
- Risk colours: red = high, amber = medium, green = low. Do not rely on colour alone; always include text or an icon.

## Testing

- Every scoring signal needs unit tests: normal case, boundary values, and empty input.
- Test `Core` with plain xUnit and no mocks. If a scoring test needs a mock, the design is wrong.
- Data-layer tests run against a real PostgreSQL via Testcontainers (`Testcontainers.PostgreSql`). There is no in-memory Postgres, and the EF InMemory provider hides provider-specific behaviour.
- Do not call the real GitHub API in tests. Put Octokit behind an interface and fake it.
- Bug fixes should include a test that fails before the fix.

## Security and secrets

- **Never commit secrets.** GitHub `ClientId` and `ClientSecret` go in `dotnet user-secrets` locally and environment variables in deployment.
- GitHub access tokens are stored server-side only and must never be sent to the browser or logged.
- Only store PR metadata (titles, authors, file paths, review and check state). Do not store source code or diffs.
- Respect GitHub rate limits: use conditional requests (ETags) where possible, paginate, and back off on 403/429 responses.

## Working style

- Make small, focused changes. Do not refactor unrelated code in the same change.
- Before adding a new package, check whether the existing stack already covers the need, and say why it is needed.
- For anything touching the database schema, create a migration and mention it in the summary.
- Ask before deleting files, rewriting migrations that have already been applied, or changing the public API shape.
- When something is ambiguous, state the assumption you made instead of silently choosing.
- Keep commit messages short and in the imperative mood (for example `Add staleness signal to scoring engine`).

## Definition of done

1. Code builds with no new warnings
2. Tests added or updated, and `dotnet test` passes
3. Frontend passes lint and typecheck
4. No secrets or debug logging left in
5. README or this file updated if setup, commands, or architecture changed
