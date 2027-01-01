using PrRadar.Core.Models;

namespace PrRadar.Api.GitHub.Demo;

/// <summary>
/// The made-up GitHub that demo mode shows: one case per feature to try by hand. Times are relative to when the
/// app started, and two things change while it runs: payments-api #43's CI finishes (and fails) after
/// <see cref="CiFinishesAfter"/>, and #45 is merged after <see cref="MergeAfter"/>.
/// <para>
/// Every id is negative. GitHub's ids are positive, so demo rows can share a database with real ones (guest demo)
/// without ever matching a real user, repository or pull request.
/// </para>
/// </summary>
public static class DemoGitHubScenario
{
    public const string Login = "demo-user";

    public static readonly GitHubUser User = new(-990_000_001, Login, "Demo User", null);

    public static readonly TimeSpan CiFinishesAfter = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan MergeAfter = TimeSpan.FromMinutes(5);

    public static IReadOnlyList<DemoRepository> Create(DateTimeOffset start) =>
    [
        PaymentsApi(start),
        WebDashboard(start),
        Platform(start),
        MobileApp(start),
        new DemoRepository(
            Repo(-990_005, Login, "legacy-billing", "Old billing service. GitHub answers 404 for it.", "Java", start.AddDays(-200)),
            IsMember: true,
            IsReviewing: false,
            PullRequests: [],
            ReviewedByDemoUser: []) { NotFound = true },
        new DemoRepository(
            Repo(-990_006, Login, "empty-sandbox", "No pull requests at all.", null, start.AddDays(-30)),
            IsMember: true,
            IsReviewing: false,
            PullRequests: [],
            ReviewedByDemoUser: []),
    ];

    /// <summary>Your own repository: high, medium and low risk, every CI state, comments, a stale draft.</summary>
    private static DemoRepository PaymentsApi(DateTimeOffset start)
    {
        var repo = Repo(-990_001, Login, "payments-api", "Payments backend. Every risk level and CI state.", "C#", start.AddHours(-1));
        var b = new Builder(repo, start);
        return new DemoRepository(
            repo,
            IsMember: true,
            IsReviewing: true,
            [
                b.Pr(41, "Rework token refresh in auth middleware", "alice", created: Days(3), updated: Hours(2), requested: ["bob"])
                    .With(
                        files:
                        [
                            File("src/auth/TokenRefresher.cs", 420, 130),
                            File("src/Payments.Data/Migrations/20261220_AddRefreshTokens.cs", 210, 0),
                            File("src/Payments.Api/appsettings.json", 4, 1),
                        ],
                        reviews: [b.Review("bob", ReviewState.ChangesRequested, Days(1))],
                        checks:
                        [
                            Passed("build"),
                            Failed("unit-tests", "Failed: 3 tests failed"),
                            Failed("integration-tests", "Timed out"),
                        ],
                        unresolved: 3),
                b.Pr(42, "Add invoice PDF export", "bob", created: Days(2), updated: Hours(5))
                    .With(
                        files: [File("src/Invoices/PdfExporter.cs", 180, 0), File("tests/Invoices.Tests/PdfExporterTests.cs", 95, 0)],
                        reviews: [b.Review("carol", ReviewState.Approved, Hours(6))],
                        checks: [Passed("build"), Passed("unit-tests")],
                        unresolved: 1),
                b.Pr(43, "Bump Npgsql from 9.0.2 to 9.0.3", "dependabot[bot]", created: Minutes(40), updated: Minutes(10), requested: [Login])
                    .With(
                        files: [File("src/Payments.Data/Payments.Data.csproj", 1, 1), File("src/Payments.Data/packages.lock.json", 12, 12)],
                        reviews: [],
                        checks: [Pending("build"), Pending("unit-tests")],
                        unresolved: 0) with
                {
                    LaterChecks = (
                        start + CiFinishesAfter,
                        [Passed("build"), Failed("unit-tests", "Failed: relation \"payments\" does not exist")]),
                },
                b.Pr(44, "WIP: try the outbox pattern for events", Login, created: Days(25), updated: Days(18), draft: true)
                    .With(files: [File("src/Events/Outbox.cs", 260, 0)], reviews: [], checks: [], unresolved: 0),
                b.Pr(45, "Fix typo in README", "carol", created: Days(1), updated: Hours(3))
                    .With(
                        files: [File("README.md", 1, 1)],
                        reviews: [b.Review("alice", ReviewState.Approved, Hours(3))],
                        checks: [Passed("lint")],
                        unresolved: 0) with { MergesAt = start + MergeAfter },
                b.Pr(46, "Add retry policy for webhook delivery", "erin", created: Days(12), updated: Days(9), requested: ["bob"])
                    .With(
                        files: [File("src/Webhooks/RetryPolicy.cs", 140, 20), File("src/Webhooks/WebhookSender.cs", 35, 10)],
                        reviews: [],
                        checks: [Passed("build"), Skipped("deploy-preview"), Failed("code-scanning", "2 new security alerts")],
                        unresolved: 2),
                b.Pr(38, "Add currency rounding rules", "alice", created: Days(9), updated: Days(3)).Closed(merged: true),
                b.Pr(39, "Try a second payment provider", "erin", created: Days(15), updated: Days(10)).Closed(merged: false),
                b.Pr(40, "Speed up ledger queries", "bob", created: Days(25), updated: Days(20)).Closed(merged: true),
            ],
            ReviewedByDemoUser: []);
    }

    /// <summary>Your own repository: a CI chip alone, a comment chip alone, no CI at all, no chips.</summary>
    private static DemoRepository WebDashboard(DateTimeOffset start)
    {
        var repo = Repo(-990_002, Login, "web-dashboard", "Frontend. Chips one at a time.", "TypeScript", start.AddDays(-1));
        var b = new Builder(repo, start);
        return new DemoRepository(
            repo,
            IsMember: true,
            IsReviewing: false,
            [
                b.Pr(12, "Upgrade to React 19 and Vite 7", "alice", created: Days(1), updated: Hours(4), requested: [Login])
                    .With(
                        files:
                        [
                            File("package.json", 8, 8),
                            File("package-lock.json", 2400, 2100),
                            File(".github/workflows/ci.yml", 5, 3),
                            File("src/main.tsx", 4, 6),
                        ],
                        reviews: [],
                        checks: [Failed("build", "Action required"), Failed("e2e", "Cancelled")],
                        unresolved: 0),
                b.Pr(13, "Add dark mode toggle", "dave", created: Hours(6), updated: Hours(1))
                    .With(
                        files: [File("src/components/ThemeToggle.tsx", 60, 0), File("src/components/ThemeToggle.test.tsx", 40, 0)],
                        reviews: [b.Review(Login, ReviewState.Commented, Hours(2))],
                        checks: [],
                        unresolved: 4),
                b.Pr(14, "Refactor chart colours", "erin", created: Days(5), updated: Days(4))
                    .With(
                        files: [File("src/charts/palette.ts", 30, 25)],
                        reviews: [b.Review(Login, ReviewState.Approved, Days(4))],
                        checks: [Passed("build"), Passed("e2e")],
                        unresolved: 0),
            ],
            ReviewedByDemoUser: [13, 14]);
    }

    /// <summary>
    /// Someone else's repository where you only review: three pull requests you review, two you must not see.
    /// </summary>
    private static DemoRepository Platform(DateTimeOffset start)
    {
        var repo = Repo(-990_003, "acme", "platform", "You only review here.", "Go", start.AddHours(-3));
        var b = new Builder(repo, start);
        return new DemoRepository(
            repo,
            IsMember: false,
            IsReviewing: true,
            [
                b.Pr(301, "Add rate limiting to the public API", "frank", created: Days(2), updated: Hours(8), requested: [Login, "gina"])
                    .With(
                        files:
                        [
                            File("internal/ratelimit/limiter.go", 210, 0),
                            File("internal/ratelimit/limiter_test.go", 120, 0),
                            File("go.mod", 2, 0),
                        ],
                        reviews: [],
                        checks: [Failed("lint", "Failed: golangci-lint found 4 issues"), Passed("test")],
                        unresolved: 2),
                b.Pr(302, "Move config loading to viper", "gina", created: Days(4), updated: Days(2))
                    .With(
                        files: [File("internal/config/load.go", 90, 140)],
                        reviews: [b.Review(Login, ReviewState.Commented, Days(2))],
                        checks: [Passed("lint"), Passed("test")],
                        unresolved: 1),
                b.Pr(303, "Fix nil pointer in health check", "frank", created: Days(1), updated: Hours(20))
                    .With(
                        files: [File("internal/health/handler.go", 6, 2), File("internal/health/handler_test.go", 25, 0)],
                        reviews: [b.Review(Login, ReviewState.Approved, Hours(20))],
                        checks: [Passed("lint"), Passed("test")],
                        unresolved: 0),
                b.Pr(304, "HIDDEN: Bump Go to 1.24 (you are not involved)", "hank", created: Days(1), updated: Hours(1), requested: ["gina"])
                    .With(files: [File("go.mod", 1, 1)], reviews: [], checks: [Failed("test", "Failed")], unresolved: 5),
                b.Pr(305, "HIDDEN: Rewrite deploy pipeline (team review only)", "gina", created: Days(3), updated: Days(1), teams: ["platform-team"])
                    .With(files: [File(".github/workflows/deploy.yml", 80, 60)], reviews: [], checks: [Passed("lint")], unresolved: 0),
            ],
            ReviewedByDemoUser: [302, 303]);
    }

    /// <summary>A repository you review in where counting comments fails, so the count is never known.</summary>
    private static DemoRepository MobileApp(DateTimeOffset start)
    {
        var repo = Repo(-990_004, "acme", "mobile-app", "You only review here. Comment counts fail.", "Kotlin", start.AddDays(-2));
        var b = new Builder(repo, start);
        return new DemoRepository(
            repo,
            IsMember: false,
            IsReviewing: true,
            [
                b.Pr(77, "Add biometric login", "ivy", created: Days(2), updated: Days(1), requested: [Login])
                    .With(
                        files: [File("app/src/main/java/com/acme/auth/BiometricLogin.kt", 300, 0)],
                        reviews: [],
                        checks: [Passed("build")],
                        unresolved: 3),
                b.Pr(78, "HIDDEN: Update translations (you are not involved)", "ivy", created: Days(1), updated: Hours(5))
                    .With(files: [File("app/src/main/res/values-de/strings.xml", 40, 12)], reviews: [], checks: [], unresolved: 0),
            ],
            ReviewedByDemoUser: [])
        { CommentCountFails = true };
    }

    private static GitHubRepo Repo(long id, string owner, string name, string description, string? language, DateTimeOffset pushedAt) =>
        new(id, owner, name, $"{owner}/{name}", description, IsPrivate: owner == Login, language, "main",
            $"https://github.com/{owner}/{name}", pushedAt);

    private static GitHubPullRequestFile File(string path, int additions, int deletions) =>
        new(path, null, additions > 0 && deletions == 0 ? "added" : "modified", additions, deletions);

    private static GitHubCheck Passed(string name) => new(name, CheckOutcome.Passed, null, null);

    private static GitHubCheck Pending(string name) => new(name, CheckOutcome.Pending, null, null);

    private static GitHubCheck Skipped(string name) => new(name, CheckOutcome.Skipped, null, null);

    private static GitHubCheck Failed(string name, string reason) => new(name, CheckOutcome.Failed, null, null, reason);

    private static TimeSpan Days(int days) => TimeSpan.FromDays(days);

    private static TimeSpan Hours(int hours) => TimeSpan.FromHours(hours);

    private static TimeSpan Minutes(int minutes) => TimeSpan.FromMinutes(minutes);

    /// <summary>Makes pull requests for one repository; times are how long before the app started.</summary>
    private sealed class Builder(GitHubRepo repo, DateTimeOffset start)
    {
        // Repository ids are negative, so pull request and review ids count down from them and stay negative too.
        private long nextReviewId = repo.Id * 1000;

        public PullRequestDraft Pr(
            int number,
            string title,
            string author,
            TimeSpan created,
            TimeSpan updated,
            IReadOnlyList<string>? requested = null,
            IReadOnlyList<string>? teams = null,
            bool draft = false) => new(new GitHubPullRequest(
                repo.Id * 1000 - number,
                number,
                title,
                author,
                null,
                draft,
                $"{repo.HtmlUrl}/pull/{number}",
                repo.DefaultBranch,
                $"feature/pr-{number}",
                $"{-repo.Id:x8}{number:x8}".PadRight(40, '0'),
                start - created,
                start - updated,
                requested ?? [],
                teams ?? [],
                []));

        public GitHubReview Review(string reviewer, ReviewState state, TimeSpan ago) =>
            new(--nextReviewId, reviewer, state, start - ago);
    }

    private sealed record PullRequestDraft(GitHubPullRequest PullRequest)
    {
        public DemoPullRequest With(
            IReadOnlyList<GitHubPullRequestFile> files,
            IReadOnlyList<GitHubReview> reviews,
            IReadOnlyList<GitHubCheck> checks,
            int unresolved) => new(PullRequest, files, reviews, checks, unresolved);

        /// <summary>Closed or merged when it was last updated: only in the closed list, for history.</summary>
        public DemoPullRequest Closed(bool merged) => new(
            PullRequest with
            {
                ClosedAt = PullRequest.UpdatedAt,
                MergedAt = merged ? PullRequest.UpdatedAt : null,
            },
            [],
            [],
            [],
            0);
    }
}
