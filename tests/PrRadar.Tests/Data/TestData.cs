using PrRadar.Core.Models;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Tests.Data;

/// <summary>Seeds rows for database tests. Every value is fixed, so tests never depend on the clock.</summary>
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    public static async Task<int> AddUserAsync(PrRadarDbContext db, string login)
    {
        var user = new User
        {
            GitHubId = Random.Shared.NextInt64(1, long.MaxValue),
            Login = login,
            EncryptedAccessToken = "not-used-by-these-tests",
            GrantedScopes = "repo",
            CreatedAt = Now,
            LastLoginAt = Now,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>Adds a tracked repository linked to <paramref name="userIds"/>.</summary>
    public static async Task<TrackedRepository> AddRepoAsync(
        PrRadarDbContext db,
        string owner,
        string name,
        params int[] userIds)
    {
        var repo = new TrackedRepository
        {
            GitHubId = Random.Shared.NextInt64(1, long.MaxValue),
            Owner = owner,
            Name = name,
            DefaultBranch = "main",
            HtmlUrl = $"https://github.com/{owner}/{name}",
            CreatedAt = Now,
            LastSyncedAt = Now,
            Users = [.. userIds.Select(id => new TrackedRepositoryUser { UserId = id, CreatedAt = Now })],
        };
        db.TrackedRepositories.Add(repo);
        await db.SaveChangesAsync();
        return repo;
    }

    /// <summary>A pull request created and last updated <paramref name="ageDays"/> days before <see cref="Now"/>.</summary>
    public static PullRequest PullRequest(
        int trackedRepositoryId,
        int number,
        int ageDays = 0,
        IEnumerable<PullRequestFile>? files = null,
        IEnumerable<PullRequestReview>? reviews = null,
        IEnumerable<PullRequestCheck>? checks = null,
        List<string>? requestedReviewers = null,
        List<string>? requestedTeams = null)
    {
        var fileList = files?.ToList() ?? [];
        return new PullRequest
        {
            TrackedRepositoryId = trackedRepositoryId,
            GitHubId = Random.Shared.NextInt64(1, long.MaxValue),
            Number = number,
            Title = $"Pull request {number}",
            AuthorLogin = "author",
            HtmlUrl = $"https://github.com/acme/api/pull/{number}",
            BaseBranch = "main",
            HeadBranch = $"feature/{number}",
            HeadSha = $"sha{number}",
            CreatedAt = Now.AddDays(-ageDays),
            UpdatedAt = Now.AddDays(-ageDays),
            Additions = fileList.Sum(f => f.Additions),
            Deletions = fileList.Sum(f => f.Deletions),
            ChangedFiles = fileList.Count,
            RequestedReviewers = requestedReviewers ?? [],
            RequestedTeams = requestedTeams ?? [],
            DetailsSyncedAt = Now,
            ChecksSyncedAt = Now,
            Files = fileList,
            Reviews = reviews?.ToList() ?? [],
            Checks = checks?.ToList() ?? [],
        };
    }

    public static PullRequestFile File(string path, int additions = 1, int deletions = 0) =>
        new() { Path = path, Status = "modified", Additions = additions, Deletions = deletions };

    public static PullRequestReview Review(string reviewer, ReviewState state, DateTimeOffset submittedAt) =>
        new() { GitHubId = Random.Shared.NextInt64(1, long.MaxValue), ReviewerLogin = reviewer, State = state, SubmittedAt = submittedAt };

    /// <summary>Marks a pull request merged (or just closed) at <paramref name="closedAt"/>.</summary>
    public static PullRequest Closed(PullRequest pullRequest, DateTimeOffset closedAt, bool merged = true)
    {
        pullRequest.State = merged ? PullRequestState.Merged : PullRequestState.Closed;
        pullRequest.ClosedAt = closedAt;
        pullRequest.MergedAt = merged ? closedAt : null;
        return pullRequest;
    }

    public static PullRequestCheck Check(string name, CheckOutcome outcome, string? failureReason = null) =>
        new() { Name = name, Outcome = outcome, FailureReason = failureReason };
}
