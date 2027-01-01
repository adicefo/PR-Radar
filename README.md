<div align="center">

# 📡 PR Radar

**Know which pull requests need attention first.**

**Live app: [pr-radar-8kn6.onrender.com](https://pr-radar-8kn6.onrender.com/)** (choose **Try the demo** to explore made-up data without a GitHub account, or sign in with GitHub; the first visit after a quiet period takes about a minute, see [free plans](#what-to-expect-on-the-free-plans))

PR Radar scores every open pull request for risk and staleness, then ranks them in a clean dashboard, so reviewers spend their time where it matters most.

![.NET](https://img.shields.io/badge/.NET-9-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-5-3178C6?logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-EF%20Core-003B57?logo=postgresql&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

[Features](#-features) · [How scoring works](#-how-scoring-works) · [Screenshots](#-screenshots) · [Tech stack](#-tech-stack) · [Getting started](#-getting-started) · [API](#-api-overview) · [Roadmap](#-roadmap)

</div>

---

## 🤔 Why PR Radar?

Every team has the same problem: a list of open pull requests with no clear order. Small, safe changes sit next to a 2,000-line migration with no reviewer, and the dangerous one is easy to miss.

PR Radar answers one question: **"Which PR should I look at first, and why?"**

It reads your repository through the GitHub API, evaluates each open PR against a set of transparent signals, and shows a ranked list with a plain-language explanation for every score.

## ✨ Features

- **Ranked PR dashboard**: open PRs sorted by risk, with colour-coded badges (🔴 high · 🟠 medium · 🟢 low).
- **Explainable scores**: every score comes with reasons such as *"touches migrations"* or *"no reviewer assigned"*, not a black box.
- **Risky file detection**: configurable glob patterns flag changes to migrations, auth, CI config, lockfiles and project files.
- **Staleness tracking**: highlights PRs waiting on review or inactive for too long.
- **Review and CI status**: red **CI failed** chips name the failed check and why, and orange chips count unresolved comments, right in the PR list.
- **Repositories you review in**: also lists repositories where you only review, and shows just the PRs you review there.
- **PR detail drawer**: score breakdown, flagged files and a review timeline in one place.
- **Tunable weights**: adjust how much each signal matters from the settings page.
- **GitHub sign-in**: works with your own repositories, including private ones you grant access to.
- **Try the demo without GitHub**: one click gives you a short-lived guest account on made-up repositories, with every feature working, including settings.
- **Background sync**: PR data is cached locally and refreshed on a schedule, so the UI is fast and API limits stay low.
- **One Docker image**: the API serves the built web app, and applies database migrations on startup.

## 🧮 How scoring works

Each PR receives a score from **0 to 100**. Every signal contributes points and a human-readable reason.

| Signal | What it looks at | Example reason |
|---|---|---|
| **Size** | Lines changed and files touched | `+1,240 / -310 across 38 files` |
| **Staleness** | Days since last activity and time waiting for review | `No activity for 9 days` |
| **Risky files** | Matches against configurable glob patterns | `Touches Migrations/` |
| **Review state** | Missing reviewers, requested changes | `No reviewer assigned` |
| **CI status** | Failing or missing checks | `2 checks failing` |
| **Test coverage hint** | Source changed without any test files changed | `No test files modified` |
| **Unresolved comments** | Review threads not resolved, plus conversation comments not hidden (bots ignored) | `3 unresolved comments` |

The default weights are Risky files 25, Size, Staleness, Review state and CI status 15 each, Unresolved comments 10, and Test coverage 5. If you saved your own settings before the unresolved comments signal existed, its weight starts at 0, so your scores stay the same until you raise it.

Scoring lives in a dedicated, dependency-free library (`PrRadar.Core`) as pure functions, so it is easy to unit test and tweak.

## 🖥️ What you'll see

| Screen | Description |
|---|---|
| **Sign in** | One-click "Sign in with GitHub", or "Try the demo" for a guest session on made-up data. |
| **Repo picker** | Searchable list of your repositories and the ones you review in, with an All / Mine / Reviewing filter. |
| **Dashboard** | A risk split and a "what's driving risk" chart above a ranked PR table, with filters for text (title, author, number, label), risk level, flagging signal and drafts. Filters live in the URL, so a filtered view can be shared. |
| **PR drawer** | Score breakdown per signal, changed files with risky ones flagged, review timeline, CI checks, and a link to GitHub. Opens from the table and can be linked with `?pr=<id>`. |
| **Settings** | Signal weights, risk thresholds, staleness and size limits, and the risky, test and source file patterns. |

## 📸 Screenshots

The screenshots below use sample data (the `acme/payments-api` repository is made up).

### Repo picker

Your GitHub repositories, with the tracked ones showing their open pull request count.

![Repo picker with tracked and untracked repositories](docs/screenshots/repo-picker.png)

### Dashboard

Risk split and "what's driving risk" chart above the ranked pull requests, each with the reasons behind its score.

![Dashboard with risk overview, filters and ranked pull request table](docs/screenshots/dashboard.png)

### PR drawer

Score breakdown per signal, changed files with risky ones flagged, reviews and CI checks.

![PR drawer showing the score breakdown, files, reviews and checks](docs/screenshots/pr-drawer.png)

### Scoring settings

Signal weights, risk thresholds, limits and file patterns, saved per user.

![Scoring settings page](docs/screenshots/settings.png)

## 🧰 Tech stack

**Backend**
- ASP.NET Core minimal API (.NET 9)
- Entity Framework Core with PostgreSQL
- Octokit.NET for the GitHub API
- `BackgroundService` for scheduled sync
- xUnit for tests

**Frontend**
- React 19 with TypeScript, built with Vite
- TanStack Query for data fetching and caching
- Tailwind CSS and shadcn/ui
- Recharts for charts

## 🗂️ Project structure

```text
pr-radar/
├── src/
│   ├── PrRadar.Api/        # Minimal API, auth, endpoints, background sync
│   ├── PrRadar.Core/       # Scoring engine and domain models (no dependencies)
│   └── PrRadar.Data/       # EF Core DbContext, entities, migrations
├── tests/
│   └── PrRadar.Tests/      # xUnit tests for scoring and services
├── web/                    # React + Vite frontend
│   └── src/
│       ├── components/
│       ├── pages/
│       └── lib/
├── docs/
├── Dockerfile              # One image: builds the web app, serves it from the API
├── docker-compose.yml      # PostgreSQL, plus the whole app under the "app" profile
├── render.yaml             # Render Blueprint for the hosted deploy (database on Neon)
├── PrRadar.sln
└── README.md
```

## 🚀 Getting started

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Node.js 22.12+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- A GitHub account

### 1. Create a GitHub OAuth App

1. Go to **GitHub → Settings → Developer settings → OAuth Apps → New OAuth App**.
2. Use these values for local development:
   - **Homepage URL:** `http://localhost:5173`
   - **Authorization callback URL:** `http://localhost:5173/api/auth/callback/github`
3. Copy the **Client ID** and generate a **Client Secret**.

The callback goes through the Vite dev server, which forwards `/api` to the API. That keeps the sign-in cookie on the same address as the web app. Always start sign-in from `http://localhost:5173`: GitHub rejects a login started from the API's own port, because the callback port would not match.

PR Radar asks for the `read:user` and `repo` scopes. `repo` is needed to see private repositories and their pull requests; GitHub OAuth Apps have no read-only version of it.

> Creating an OAuth App is free. No paid API key is required.

### 2. Configure secrets

From the repository root:

```bash
cd src/PrRadar.Api
dotnet user-secrets init
dotnet user-secrets set "GitHub:ClientId" "<your-client-id>"
dotnet user-secrets set "GitHub:ClientSecret" "<your-client-secret>"
```

### 3. Set up the database

Copy the two templates, then replace `change_me` with the same password in both copies. The copies are ignored by Git.

```bash
cp .env.example .env
cp src/PrRadar.Api/appsettings.Development.example.json src/PrRadar.Api/appsettings.Development.json
docker compose up -d
```

The container listens on host port `5433`.

### 4. Run the API

```bash
cd src/PrRadar.Api
dotnet ef database update --project ../PrRadar.Data
dotnet run
```

The API starts on `http://localhost:5164`.

### 5. Run the frontend

```bash
cd web
npm install
npm run dev
```

Open **http://localhost:5173** and sign in with GitHub. Choose **Track and sync** on a repository, then **View pull requests** to see its open PRs ranked by risk, each with the reasons behind its score.

The API refuses to start until `GitHub:ClientId` and `GitHub:ClientSecret` are set, and its error message says which one is missing.

### 6. Run the tests

```bash
dotnet test
```

Docker must be running: data and sync tests start a throwaway PostgreSQL 17 container with [Testcontainers](https://dotnet.testcontainers.org/). Scoring tests need nothing but .NET.

For the frontend, run `npm run lint` and `npm run typecheck` from `web/`.

### Try it with demo data

To try every scenario without setting up real repositories, run the API in demo mode:

```bash
dotnet run --project src/PrRadar.Api --launch-profile demo
```

You still sign in with GitHub, but you become **Demo User** (`demo-user`) and the API never calls GitHub. Instead it serves made-up data (`src/PrRadar.Api/GitHub/Demo/DemoGitHubScenario.cs`): your own repositories, and repositories at `acme` where you only review. Between them they cover every risk level, failing, timed-out, cancelled, running and missing CI, unresolved comments, stale drafts, a comment count that fails, and a repository GitHub answers 404 for. Two things change while the app runs: `payments-api` #43's CI fails 2 minutes after start, and #45 is merged after 5 minutes. Pull requests titled `HIDDEN` must never show up.

Demo mode works only in the Development environment. It uses its own database, `prradar_demo`, which it creates and migrates on startup, so it never mixes with your real data. Restarting the API starts the scenario over. Demo links point to GitHub pages that don't exist.

### Guest demo

With `GuestDemo:Enabled` on (the live app, and the `http` launch profile locally), the sign-in page also offers **Try the demo**. It needs no GitHub account:

- Each visitor gets their own guest user (`IsGuest`), already tracking the demo repositories that have pull requests. Settings, tracking and syncing all work as for a real user.
- A guest's stored token is a fixed demo value. `GuestDemoGitHubApi` answers calls made with it from the demo scenario and sends every other call to GitHub, so a guest never reaches GitHub and a real token never reaches the demo data.
- Demo ids are negative and GitHub's are positive, so demo rows share the database with real ones without ever matching them.
- A guest is deleted when they sign out, or after `GuestDemo:SessionHours` by a cleanup job. Their cookie expires at the same moment.
- One IP address can start `GuestDemo:SessionsPerHourPerAddress` guest sessions per hour (an IPv6 address counts as its whole /64 block), and at most `GuestDemo:MaxActiveGuests` guests exist at once; past that, starting a demo answers `503` until guests end or expire.

Unlike demo mode, the guest demo works in any environment and next to real users.
### Run the whole app in Docker

To try PR Radar without the .NET SDK or Node.js, build and run it as one container next to the database:

1. Create a second GitHub OAuth App (or change the callback of your first one) with:
   - **Homepage URL:** `http://localhost:8080`
   - **Authorization callback URL:** `http://localhost:8080/api/auth/callback/github`
2. Put its client ID and secret in `.env` as `GITHUB_CLIENT_ID` and `GITHUB_CLIENT_SECRET` (next to `POSTGRES_PASSWORD`).
3. Start it:

   ```bash
   docker compose --profile app up -d --build
   ```

Open **http://localhost:8080**. The API serves the web app from the same address and creates or updates the database schema on startup (`Database:MigrateOnStartup` is on in the image). Without `--profile app`, `docker compose up -d` still starts only the database.

## ☁️ Deploy to Render and Neon

The same Docker image runs as a free [Render](https://render.com) web service, with the database on [Neon](https://neon.com). `render.yaml` describes the service.

### 1. Create the database on Neon

1. Create a project in the same region as the Render service. `render.yaml` uses Frankfurt, which is AWS `eu-central-1` on Neon.
2. Open **Connect** and turn **Connection pooling off**. The direct host is the one without `-pooler`. A single small instance doesn't need the pooler, and migrations are simpler without it.
3. Neon shows a `postgresql://` URL. Npgsql needs key=value format, so rewrite it like this:

   ```text
   Host=ep-xxx.eu-central-1.aws.neon.tech;Database=neondb;Username=neondb_owner;Password=<password>;SSL Mode=Require
   ```

You don't need to create any tables: the app applies the migrations when it starts.

### 2. Create a GitHub OAuth App for production

Create a new OAuth App, keeping the local one. The live app runs at `https://pr-radar-8kn6.onrender.com` (Render adds the suffix to the service name `pr-radar`; a new service gets a different one), so use:

- **Homepage URL:** `https://pr-radar-8kn6.onrender.com`
- **Authorization callback URL:** `https://pr-radar-8kn6.onrender.com/api/auth/callback/github`

### 3. Create the service on Render

1. Go to **New → Blueprint** and pick this repository.
2. Enter the three secret values:
   - `ConnectionStrings__PrRadar`: the string from step 1
   - `GitHub__ClientId` and `GitHub__ClientSecret`: from step 2
3. Deploy. The deploy goes live once `/api/health` reports the database as healthy.

`render.yaml` also sets two values:

- `PORT=8080`: the port the image listens on.
- `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`: Render ends HTTPS at its proxy and passes plain HTTP to the container. This setting makes the app trust the proxy's `X-Forwarded-Proto` header, so the GitHub callback URL uses `https` and the sign-in cookie is marked `Secure`. Without it, sign-in breaks. Set it only behind a proxy, never in the Dockerfile.

### Automatic deploys

Building and deploying are two separate pipelines, each in its own file:

| Pipeline | File | Job |
|---|---|---|
| **CI** | `.github/workflows/ci.yml` (GitHub Actions) | Format check, build and tests for the backend; lint, typecheck, tests and build for the frontend. Runs on every pull request to `main` and on every push to `main`. |
| **Deploy** | `render.yaml` (Render Blueprint) | Describes the service, its settings and its secrets. `autoDeployTrigger: checksPass` makes Render deploy a new commit on `main` only after its GitHub checks pass. |

What happens when a pull request is merged:

1. The merge commit lands on `main`, and CI runs on it.
2. When every check passes, Render builds the Docker image and swaps in the new version. New database migrations are applied on startup.
3. If a check fails, Render does not deploy and the live app keeps running the previous version. Render also does not deploy when no check ran, which is why `ci.yml` runs on pushes to `main`.

Deploy status, build logs and rollbacks are in the Render dashboard: open the service and use its **Events** tab (**Rollback** puts a previous deploy back). To redeploy without a code change, use **Manual Deploy**.

Secrets (`ConnectionStrings__PrRadar`, `GitHub__ClientId`, `GitHub__ClientSecret`) are set once in Render and never appear in git or in GitHub Actions. Optionally, protect `main` under **Settings → Branches** so a pull request needs CI to pass before it can be merged.

### What to expect on the free plans

- Render stops a free service after 15 minutes without traffic. The next visit takes about a minute to start it again.
- The background sync runs only while the service is awake. It syncs every tracked repository when it starts, so the data is fresh once the page loads.
- Neon suspends the database after 5 minutes idle and wakes it in well under a second.
- Don't point an uptime pinger at `/api/health`. It queries the database, so the pings would keep Neon awake and use up its monthly compute hours.
- All state lives in Neon, including the Data Protection keys that encrypt GitHub tokens, so a Render restart signs no one out.

## ⚙️ Configuration

| Key | Description | Default |
|---|---|---|
| `GitHub:ClientId` | OAuth App client ID | none |
| `GitHub:ClientSecret` | OAuth App client secret | none |
| `GitHub:Scopes` | OAuth scopes requested at sign-in | `read:user`, `repo` |
| `Sync:Enabled` | Turns the background sync on or off (manual sync always works) | `true` |
| `Sync:IntervalMinutes` | How often PRs are refreshed (1 to 1440) | `15` |
| `Sync:ClosedHistoryDays` | Days of closed and merged PRs kept for insights; a repo's first sync fetches this much history (1 to 365) | `90` |
| `Sync:ManualSyncPermitLimit` | Manual syncs one user may start per window (1 to 100) | `5` |
| `Sync:ManualSyncWindowSeconds` | Length of that window in seconds (1 to 3600) | `60` |
| `Sync:ManualSyncLimitScope` | What the manual sync limit counts: `User` (all of a user's syncs) or `UserAndRepo` (each repo separately) | `User` |
| `ConnectionStrings:PrRadar` | PostgreSQL connection string | none |
| `Database:MigrateOnStartup` | Apply pending database migrations before the app starts | `false` (`true` in the Docker image) |
| `DemoGitHub:Enabled` | Serve made-up GitHub data instead of calling GitHub (Development only; see *Try it with demo data*) | `false` |
| `GuestDemo:Enabled` | Show **Try the demo** on the sign-in page: guest sessions on made-up data, next to real users (see *Guest demo*) | `false` (`true` in `render.yaml`) |
| `GuestDemo:SessionHours` | How long a guest session lasts before the guest is deleted (1 to 168) | `24` |
| `GuestDemo:SessionsPerHourPerAddress` | Guest sessions one IP address may start per hour (1 to 1000) | `10` |
| `GuestDemo:MaxActiveGuests` | Guests that may exist at once; past it, a new guest is refused with `503` (1 to 100000) | `200` |
| `DemoGitHub:DatabaseName` | The database demo mode uses instead of the one in the connection string | `prradar_demo` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | Trust `X-Forwarded-Proto` and `X-Forwarded-For` from a TLS-terminating proxy. Turn it on behind Render or similar, never on a container exposed directly | `false` (`true` in `render.yaml`) |
| `PORT` | The port Render forwards traffic to. It must match the port the image listens on | `8080` in `render.yaml` |

In environment variables, replace `:` with `__`, for example `GitHub__ClientId` or `ConnectionStrings__PrRadar`.

Scoring settings (signal weights, risk thresholds, days before a PR counts as stale, and the risky, test and source file patterns) are stored per user in the database and read and written through `/api/settings`. Until a user saves their own, the defaults apply (for example, stale after 7 days).

## 🔌 API overview

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/api/auth/login?returnUrl=/` | Starts GitHub sign-in (open it in the browser, not with fetch) |
| `GET` | `/api/auth/me` | The signed-in user (with `isGuest`), or `401` |
| `POST` | `/api/auth/logout` | Signs out; a guest is deleted |
| `GET` | `/api/auth/demo` | Whether the guest demo is on, and how many hours a session lasts |
| `POST` | `/api/auth/demo` | Signs in as a new guest on made-up data (`404` while the guest demo is off; `429` with `Retry-After` past the per-address limit; `503` while the guest cap is reached; does nothing if already signed in) |
| `GET` | `/api/repos` | Repositories the signed-in user belongs to (`isMember`) or reviews in (`isReviewer`) (from GitHub, cached for 2 minutes) |
| `GET` | `/api/repos/tracked` | Repositories you track, with open PR count and last sync time or error |
| `POST` | `/api/repos/{owner}/{name}/sync` | Track the repository and refresh its PRs now (`404` if you can't see it; `429` with `Retry-After` while GitHub rate limits your token or you exceed the manual sync limit) |
| `DELETE` | `/api/repos/{owner}/{name}/track` | Stop tracking; the repo's stored PRs are deleted once nobody tracks it (`404` if you don't track it) |
| `GET` | `/api/repos/{owner}/{name}/pulls` | Open PRs scored with your settings, highest score first, each with every signal's points and reason, failed checks and unresolved comment count (`404` unless you track the repo). Where you are only a reviewer, just the PRs you review |
| `GET` | `/api/pulls/{id}` | PR detail: state (open, closed or merged), score breakdown, flagged files, review timeline, checks and why they failed (`404` unless you can see it in the list above) |
| `GET` / `PUT` | `/api/settings` | Read or replace your scoring settings (`PUT` returns `400` listing every invalid value) |
| `GET` | `/api/settings/defaults` | The settings every user starts with, for "reset to defaults" |
| `GET` | `/api/insights/{owner}/{name}` | Aggregated metrics for charts (planned) |

Enum values (risk level, signal, review state, check outcome) are sent as names, for example `"High"`. Scores are worked out on every read, not stored, because staleness changes over time.

## 🔒 Privacy and rate limits

- PR Radar only reads metadata it needs (titles, authors, changed file paths, review and check status). It does not store source code.
- Authenticated requests get roughly 5,000 GitHub API calls per hour. Local caching and scheduled sync keep usage far below that, and manual syncs are limited per user.
- Closed and merged PRs are kept for `Sync:ClosedHistoryDays` (metadata only, as above) for the insights page, then deleted.
- A failed check's reason is its short title or description only, never its logs. For comments, only the number still open is stored.
- An organisation that restricts OAuth apps stays hidden until it approves PR Radar, including repositories you review in.
- Tokens are stored server-side and never exposed to the browser.

## 🗺️ Roadmap

- [x] Docker image and Compose setup
- [x] Deploy to a hosted environment (Render and Neon)
- [ ] GitHub webhooks for instant updates
- [ ] Insights page: merged PRs per week, age distribution, largest PRs and reviewer load
- [ ] Slack and email digest of high-risk PRs
- [ ] Multi-repo and organisation-wide view
- [ ] Flaky-test detection from CI history
- [ ] AI-generated PR summaries

## 🤖 Build with Claude Code

The repository ships with Claude Code helpers in `.claude/`. Subagents are started by Claude (or by name, for example "use the security-auditor"). Claude also starts them on its own where the description says "proactively". Skills are slash commands you type.

**Subagents** (`.claude/agents/`)

| Name | Access | Use it for |
|---|---|---|
| `pr-reviewer` | Read-only | General code review before opening or merging a pull request, and after finishing a feature or bug fix |
| `scoring-reviewer` | Read-only | Checking changes to `PrRadar.Core` against the scoring rules (every signal has points and a reason, no hardcoded weights, no dependencies) |
| `security-auditor` | Read-only | Looking for security problems in changes that touch sign-in, user input, secrets, configuration, dependencies or GitHub calls |
| `test-writer` | Edits only `tests/` | Writing missing tests for new or changed code; never touches production code |

**Skills** (`.claude/skills/`)

| Name | How to run | Purpose |
|---|---|---|
| `/add-signal <name>` | You type it (Claude won't start it on its own) | Adds a scoring signal end to end: the signal and its tests in `PrRadar.Core`, scorer registration, the weight in settings (API, database migration, web) and the README, then runs `scoring-reviewer` |
| `/verify [backend\|frontend]` | You type it, or Claude runs it before calling a task done | Runs everything CI runs: format check, build and tests for the backend; lint, typecheck, tests and build for the web app |

**Hooks and permissions** (`.claude/settings.json`, shared by everyone who clones the repo; put personal overrides in the git-ignored `.claude/settings.local.json`). Hooks are scripts in `.claude/hooks/` that run on every edit, so rules `CLAUDE.md` can only ask for are enforced:

| Hook | When | What it does |
|---|---|---|
| `guard.mjs` | Before Claude edits a file | Blocks edits to `.env` files (`.env.example` is fine) and to migrations already committed, including the model snapshot. Model changes go in a new migration |
| `after-edit.mjs` | After Claude edits a file | Runs `dotnet format` on a changed C# file (migrations excluded) and `oxlint` on a changed web file, and shows Claude any problem to fix |

The same file allows the read-only and check commands Claude needs most (`dotnet build`, `test` and `format`; `npm run lint`, `typecheck` and `build`; `git status`, `diff` and `log`) without a prompt, and denies reading `.env`. Hooks only see Claude's file edits, not shell commands such as `sed`, so they are a guard rail, not a lock.

Project rules for Claude live in [`CLAUDE.md`](CLAUDE.md).

## 🤝 Contributing

Contributions are welcome.

1. Fork the repo and create a branch: `git checkout -b feature/my-change`
2. Make your changes and add tests where it makes sense
3. Run `dotnet test`, and `npm run lint` and `npm run typecheck` in `web/`
4. Open a pull request describing what and why

## 📄 License

Released under the [MIT License](LICENSE).

---