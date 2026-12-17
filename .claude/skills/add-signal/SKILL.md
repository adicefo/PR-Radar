---
description: Scaffold a new scoring signal in PrRadar.Core with tests and registration. Use when asked to add or create a scoring signal.
disable-model-invocation: true
---

Add a new scoring signal named $ARGUMENTS.

Follow the existing signals in src/PrRadar.Core/Signals as the pattern (read one first).

1. Create `$ARGUMENTS`Signal.cs in src/PrRadar.Core/Signals.
2. It takes the PR snapshot and scoring options, and returns points, max points and a reason.
   - Points scale from a 0-1 fraction multiplied by max points and the configured weight.
   - Return a null reason when points are 0.
   - The reason must be plain language with real numbers, for example "No activity for 9 days".
3. Rules: no package references, no I/O, no DateTime.UtcNow (use the injected "now"), no hardcoded thresholds (read them from options).
4. Register the signal in the scorer. Do not change the scorer's logic.
5. Add the default weight and threshold to the scoring options, and keep max points across all signals at 100.
6. Add xUnit tests in tests/PrRadar.Tests: normal case, each boundary, and empty or missing data.
7. Run `dotnet test`. Fix failures before finishing.
8. Report: files created, the new signal's max points, and which other signal maxima you adjusted.
9. Finally, run the `scoring-reviewer` subagent on your changes. If it reports FAIL, fix every finding and run it again. Only finish when it reports PASS.