# Day 9: reviewer repositories, CI failed chip, unresolved comments chip

Status: implemented on `feature/ci-indicator`.

## Goal

1. The repository page also lists repositories where I am a reviewer, not only ones I own or belong to. In those, I see only the PRs I review.
2. The PR list shows a red **CI failed** chip with the reason. Today this is visible only in the drawer's Checks section.
3. The PR list shows an orange **Unresolved comments** chip when review threads are still open, and they raise the risk score.

## Before starting

Merge `feature/polish`, then cut `feature/ci-indicator` from freshly pulled `main`. One commit per part, in the order below.

## Part 1: CI failed chip

Check names and outcomes are already synced. The reason a check failed is not.

**Backend**
- `GitHubCheck`, `PullRequestCheck` entity: add nullable `FailureReason`. Set it only for failed checks:
  - Check run: text for the conclusion ("Failed", "Timed out", "Cancelled", "Action required", "Failed to start"), followed by the run's `output.title` when there is one.
  - Commit status: its `description`.
  - Cut to 200 characters. Do not store output summaries, annotations or logs, because they can contain source code.
- The conclusion-to-text mapping goes in `GitHubStateMapper`, next to the outcome mapping.
- `PullRequestSummaryResponse`: add `failedChecks`, a list of `{ name, reason, detailsUrl }`. The list query already loads checks, so this adds no query.
- `PullRequestCheckResponse`: add `failureReason` for the drawer.
- A check reported as both a check run and a commit status counts once. `CiStatusSignal` already does this; share that rule instead of writing it twice.

**Frontend**
- `web/src/lib/api.ts`: parse the new fields.
- New `PullRequestChips.tsx`, used in the list row beside Draft and the labels.
- Text: `CI failed: build` for one check, `CI failed: build +2` for more. Truncate long names. The tooltip lists every failed check with its reason.
- Clicking the chip opens the drawer, so the reasons are reachable by keyboard and on touch screens. The drawer shows each reason under its check.

**Rules**
- The chip depends on the failed checks, not on score points. It must still show when the CI weight is set to 0.
- Rows synced before this change have no reason until their checks are fetched again (up to 6 hours for idle PRs). Until then the chip shows the check name only.

## Part 2: Unresolved comments chip

GitHub's REST API does not say whether a review thread is resolved. Only GraphQL does (`reviewThreads.isResolved`).

**Backend**
- `IGitHubApi.GetUnresolvedThreadCountsAsync(token, owner, name)` returns the count per open PR number. Implement it in `OctokitGitHubApi` by posting to `/graphql` over the existing Octokit connection, so no new package is needed.
- One query covers 50 open PRs with up to 100 threads each; page through the PRs. For a PR with more than 100 threads, page its threads too, so the count is right.
- GraphQL reports many errors with HTTP 200 and an `errors` array. Map those to the existing GitHub exceptions, including rate limit and not found.
- Fetch on **every** sync. Resolving a thread is not guaranteed to change the PR's `updated_at`, so the current "only when updated" rule could leave a stale chip.
- If only this call fails with `GitHubUnavailableException`, log it, keep the old counts and finish the sync. Rate limit and rejected-token errors propagate as they do today.
- `PullRequest` entity: add nullable `UnresolvedThreads`. Null means "not fetched yet", which is different from 0.
- Add `unresolvedThreads` to the list and detail responses. Store the count only, never comment text.

**Frontend**
- Orange chip with a comment icon: `1 unresolved comment`, `3 unresolved comments`. Hidden for 0 and null.
- Show the count in the drawer's Reviews section too.
- Orange must be distinguishable from the amber used for medium risk. The icon and text carry the meaning, not the colour.

**Scoring**
- New `UnresolvedCommentsSignal` in `PrRadar.Core`, with a matching `ScoringSignal` value and `SignalWeights` property. The thread count is added to `PullRequestSnapshot`.
- Points: 1 open thread gives half the weight, 2 give three quarters, 3 or more give all of it. 0 gives nothing.
- Reasons: "3 unresolved review comments", "No unresolved review comments", and "Review comments not checked yet" (0 points) when the count is null.
- Default weight 10. The defaults already add up to the 100-point maximum, so Size and Staleness each go from 20 to 15.
- Users with saved settings get weight 0 for the new signal. Their weights may already total 100, and their scores should not change without them choosing it. They can raise it on the settings page.
- Users on the defaults will see their scores shift slightly.
- Add the weight to `ScoringSettings`, `SignalWeightsDto`, `ScoringSettingsService` (including its weight-total check), `api.ts` and `signals.ts`. The settings page, signal filter and charts then pick it up from `SCORING_SIGNALS`.
- `PUT /api/settings` requires every weight, so the API and frontend must ship together.
- The chip shows whenever the count is above 0, even with the weight at 0.

**Meaning:** one "unresolved comment" is one open review thread on the code, or one conversation comment that is not hidden and not from a bot. GitHub cannot mark a conversation comment as resolved, so hiding it clears it. Replies in a thread are not counted. Outdated threads count while they are unresolved. (Changed after the first try: comments typed in the conversation box were expected to show.)

## Part 3: Repositories where I am a reviewer

The current list already includes repositories I own, collaborate on or reach through an organisation. What is missing is mostly public repositories where I review without being a member, and any marking of which repositories I review in.

**Backend**
- `IGitHubApi.GetReviewingRepositoriesAsync(token)`: GraphQL search for `is:pr review-requested:@me` and `is:pr reviewed-by:@me`, most recently updated first, up to 100 results each. Read the repository fields from the same response, so there is no extra call per repository.
- `RepoService.ListForUserAsync` merges both lists by GitHub id, inside the existing 2-minute cache. If the search fails with `GitHubUnavailableException`, return the normal list without it.
- `RepoResponse`: add `isReviewer` (I review there) and `isMember` (it was in the normal list).
- `TrackAndSyncAsync` uses this list to prove access. Search runs with the user's own token and returns only what they can see, so that check stays valid.
- **Prevent lost repositories:** a tracked repository can drop out of the search results later. A manual sync would then answer 404, and its card would disappear. When the user already tracks the repository, skip the list check and sync with their token. GitHub's own 404 still removes the link.

**Only the PRs I review**
- This applies to reviewer-only repositories (`isReviewer` and not `isMember`). In repositories I own or belong to, I still see every PR, even if I also review there.
- I review a PR when I am in its requested reviewers or have submitted a review on it, and I am not its author. (GitHub records an author's replies as reviews.) Logins are compared without regard to case. Team requests need no handling, because team members belong to the organisation and so get the full list.
- `TrackedRepositoryUser`: add `ReviewerOnly`, set when tracking and refreshed on every manual sync that finds the repository in the list. The link is per user, so two users can see different PRs in the same repository.
- Put the rule in one shared query filter, used by the PR list, the PR detail (`404` for other PRs) and the open PR count on the repository card.
- Ranks and charts cover only the visible PRs.

**Sync cost:** a large public repository can have thousands of open PRs, and each costs about three calls. When every user tracking a repository is reviewer-only:
- Find the relevant PR numbers with a GraphQL search per user (`repo:owner/name is:pr is:open`, with `review-requested:<login>` and `reviewed-by:<login>`), and fetch files, reviews, checks and threads only for those.
- Do not store the other open PRs or closed PRs that were never stored.
- A stored PR that is still open but no longer relevant must not be treated as closed.
- Once a full member tracks the repository, the next sync fetches everything.

**Frontend**
- Filter on the repository page: **All / Mine / Reviewing**, kept in the URL like the PR filters. "Mine" means `isMember`.
- "Reviewer" badge on the card, and an empty state for "Reviewing".
- In a reviewer-only repository, the PR page says "Showing only pull requests you review", with a matching empty state. `TrackedRepoResponse` gets `reviewerOnly` for this.
- Show tracked repositories that are missing from the GitHub list, using the data from `/api/repos/tracked`.
- Rename the "Your repositories" heading to "Repositories".

**Limit:** an organisation that restricts OAuth apps stays hidden until it approves PR Radar. Mention this in the README.

## Database

One migration, `AddReviewSignals`. Existing rows need no backfill:
- `PullRequestChecks.FailureReason`: nullable
- `PullRequests.UnresolvedThreads`: nullable
- `ScoringSettings.UnresolvedCommentsWeight`: default 0
- `TrackedRepositoryUsers.ReviewerOnly`: default false

## Tests

- `GitHubStateMapper`: text for each conclusion, missing output title, truncation.
- `UnresolvedCommentsSignal`: 0, 1, 2, 3 and many threads, null, weight 0. Default weights still add up to 100.
- Settings: the new weight is saved and counted in the total; settings saved earlier load with 0 and keep their scores.
- Reviewer-only access: requested, already reviewed, neither, my own PR, different letter case, and a member of the same repository who sees everything. Cover the list, the detail and the open count.
- Reviewer-only sync: details fetched only for relevant PRs; an irrelevant open PR is not marked closed; full sync once a member tracks it.
- Sync: failure reason stored; thread count updated when `updated_at` is unchanged; old count kept when the thread call fails.
- Read service: `failedChecks` present with CI weight 0, duplicate check names counted once, null versus 0 threads.
- `RepoService`: merge without duplicates, both flags, fallback when search fails.
- Tracking: a reviewer repository can be tracked; a tracked repository missing from the list still syncs; an untracked, unlisted one is still 404.
- GraphQL response parsing: success, `errors` with HTTP 200, paging. Use saved JSON, never the real API.
- By hand: a PR with failing CI, a PR with an open thread (resolve it, sync, chip disappears), and a public repository where I am only a reviewer.

## Done when

- All three goals work in the running app.
- `dotnet test`, `npm run lint` and `npm run typecheck` pass.
- `README.md` describes the chips, the new signal and its default weights, and reviewer repositories. `CLAUDE.md` mentions the GraphQL calls behind `IGitHubApi`.

## Decisions (2026-12-21)

- Unresolved comments show a chip **and** raise the risk score.
- "Reviewer" covers both requested reviews and reviews already submitted.
- A reviewer-only repository shows only the PRs I review.

## Not in day 9

Deploy, webhooks, list filters for the new chips, and one combined "PRs waiting for my review" page.
