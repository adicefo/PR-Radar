---
description: Add a new scoring signal end to end: the signal and its tests in PrRadar.Core, scorer registration, the settings weight (API, database migration, web) and docs. Use when asked to add or create a scoring signal.
disable-model-invocation: true
---

Add a new scoring signal named $ARGUMENTS. Use it as a PascalCase name without the "Signal" suffix; below it is `<Name>`.
If what the signal should measure is not clear from the name, ask before writing code.

Read these first. They are the pattern, and the newest signal shows every place a signal touches:
- `src/PrRadar.Core/Scoring/Signals/UnresolvedCommentsSignal.cs` and `tests/PrRadar.Tests/Scoring/UnresolvedCommentsSignalTests.cs`
- `src/PrRadar.Core/Scoring/SignalResult.cs`
- `src/PrRadar.Data/Migrations/20261221161253_AddReviewSignals.cs` (how a weight column was added)

## How a signal works

A signal is a `public static class <Name>Signal` in `src/PrRadar.Core/Scoring/Signals/` (namespace `PrRadar.Core.Scoring.Signals`) with a static `Evaluate(...)` that returns a `SignalResult`. It takes the data it needs and the `int weight`. Thresholds come in from `ScoringOptions` (see `SizeSignal`), never as literals.

Build the result with `SignalResult.FromFraction(ScoringSignal.<Name>, fraction, weight, reason)`. Do not create `new SignalResult(...)` or work out points yourself:
- `fraction` is 0 to 1. It is clamped, and NaN counts as 0.
- Points are `fraction * weight`, rounded to the nearest whole point (halves away from zero). `MaxPoints` is the weight.
- A blank `reason` or a negative `weight` throws.

**Every result has a reason, including 0 points.** Describe the state: "No unresolved comments", "Comments not checked yet", "Draft: not ready for review". Reasons are plain language with real numbers ("3 unresolved comments"); use `Plural` for counts. Missing or unknown data gives 0 points, because it is not evidence of a problem.

Core rules: no package references, no I/O, no `DateTime.UtcNow` (take `now` as a parameter, like `StalenessSignal`), no hardcoded thresholds, weights or patterns.

If the signal needs data PR Radar does not have yet (a new field on `PullRequestSnapshot`, a new GitHub call, a new column on pull requests), that is a larger change through `PullRequestSyncService`, `IGitHubApi`, `FakeGitHubApi` and `DemoGitHubScenario`. Stop and tell the user what it needs before doing any of it.

## Steps

1. **Signal:** create `<Name>Signal.cs` as above.
2. **Enum and weights:** add `<Name>` at the end of `ScoringSignal`. In `SignalWeights` add the property with its default and a case in `For`.
3. **Default weights still add up to 100.** `ScoringOptionsTests` checks it. Choose the new default and lower other defaults to pay for it. Write down which you changed and why, and update the default-weights sentence in `README.md`.
4. **Scorer:** add `<Name>Signal.Evaluate(...)` to the `signals` array in `PullRequestScorer.ScoreOne`. Do not change anything else in the scorer.
5. **Settings API** (`src/PrRadar.Api/Settings/`):
   - add `<Name>` to `SignalWeightsDto`
   - add it to the `all` weights array in `ScoringSettingsService` (the total-weight check), and to each place that maps weights between the DTO, `ScoringOptions` and the database row
6. **Database:** add `<Name>Weight` to the `ScoringSettings` entity in `PrRadar.Data`, then create a migration: `dotnet ef migrations add Add<Name>SignalWeight --project src/PrRadar.Data --startup-project src/PrRadar.Api`. Its column must default to **0** like `UnresolvedCommentsWeight`, so users who already saved settings keep the same scores until they raise the weight. Users without saved settings get the new defaults. Never edit an existing migration.
7. **Web** (`web/src/lib/`): add `<Name>` to `SCORING_SIGNALS` and `WEIGHT_KEYS` in `api.ts` (the key is camelCase), and to `SIGNAL_LABELS` and `SIGNAL_DESCRIPTIONS` in `signals.ts`. Both are `Record<ScoringSignal, string>`, so `npm run typecheck` fails if one is missed.
8. **Tests** in `tests/PrRadar.Tests/Scoring/<Name>SignalTests.cs`: plain xUnit, no mocks, fixed `now`. Cover the normal cases, each boundary, empty or missing data, and a zero weight (0 points, reason still set). Assert whole results, for example `new SignalResult(ScoringSignal.<Name>, 5, 10, "reason")`. Update tests that build every weight by hand (for example in `PullRequestScorerTests` and `tests/PrRadar.Tests/Settings/`); the compiler points at them.
9. **Docs:** add the signal to the scoring table in `README.md`.
10. **Verify:** run `/verify`, and fix failures before going on.
11. **Review:** run the `scoring-reviewer` subagent on your changes. If it reports FAIL, fix every finding and run it again. Only finish when it reports PASS.

## Report

Files created, the new signal's default weight, which other defaults you changed, the migration name (CLAUDE.md asks for it in the summary), and anything you assumed.
