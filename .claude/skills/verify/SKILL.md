---
description: Run every backend and frontend check CI runs (format, build, tests, lint, typecheck, web build) and report what passed. Use before declaring a task done or opening a pull request.
---

Run all checks and report the result. `$ARGUMENTS` can be `backend` or `frontend` to run only that half; with no argument run both. Start the two halves in parallel, and run both to the end even if one fails.

## Backend (repository root)

1. Docker must be running: the data and sync tests start a PostgreSQL container with Testcontainers. Check `docker info`. If it is not running, say so plainly instead of skipping those tests quietly.
2. `dotnet format --verify-no-changes --exclude src/PrRadar.Data/Migrations/`. If it fails, run the same command without `--verify-no-changes`, then check again, and tell the user which files it reformatted.
3. `dotnet test` (it builds first). Report passed and failed counts, and name each failing test with its message.

If the build fails with a file locked by a running `PrRadar.Api` process, the user's API is running. Do not stop it. Run `dotnet test --artifacts-path <a new temp folder outside the repository>` instead, and delete that folder afterwards.

## Frontend (`web/`)

If `node_modules` is missing, run `npm ci` first. Then, in order: `npm run lint`, `npm run typecheck`, `npm test --if-present`, `npm run build`. Run them all even if one fails.

## Report

A short table: check, pass or fail, and for failures the first useful error lines (file and message). Say what you did not run and why. Do not fix failing tests or code unless the user asks; report them.
