# PR Radar

Track your GitHub PRs simply and easily. PR Radar scores every open pull request for risk and staleness and ranks them, so you can see which PR needs attention first.

## Stack

- **Backend:** ASP.NET Core minimal API (.NET 9), EF Core + PostgreSQL, Octokit.NET
- **Frontend:** React 19 + TypeScript (Vite), TanStack Query, Tailwind CSS + shadcn/ui, Recharts
- **Tests:** xUnit

## Project layout

```text
src/PrRadar.Api/      Minimal API, GitHub OAuth, endpoints, background sync
src/PrRadar.Core/     Scoring engine and domain models (no dependencies)
src/PrRadar.Data/     EF Core DbContext, entities, migrations
tests/PrRadar.Tests/  xUnit tests
web/                  React + Vite frontend
```

## Prerequisites

- .NET SDK 9.0
- Node.js 22.12 or later
- Docker Desktop (for the local PostgreSQL database)

## Getting started

```bash
# 1. Start PostgreSQL (dev credentials live in docker-compose.yml)
docker compose up -d

# 2. Restore local tools (dotnet-ef) and run the API on http://localhost:5164
dotnet tool restore
dotnet run --project src/PrRadar.Api

# 3. In a second terminal, run the web app on http://localhost:5173
cd web
npm install
npm run dev
```

The Vite dev server proxies `/api` to the API, so the browser never needs CORS in development. Open http://localhost:5173: the page shows the API and database health.

### Secrets

GitHub OAuth credentials are never committed. Store them with user secrets:

```bash
dotnet user-secrets set "GitHub:ClientId" "<id>" --project src/PrRadar.Api
dotnet user-secrets set "GitHub:ClientSecret" "<secret>" --project src/PrRadar.Api
```

## Checks

```bash
dotnet build && dotnet test
cd web && npm run lint && npm run typecheck && npm run build
```
