using PrRadar.Api.GitHub.Demo;

namespace PrRadar.Tests.GitHub.Demo;

/// <summary>
/// Guests share the production database with real users, so demo ids must never be ones GitHub could use.
/// </summary>
public sealed class DemoGitHubScenarioTests
{
    private static readonly IReadOnlyList<DemoRepository> Repositories =
        DemoGitHubScenario.Create(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Every_user_repository_pull_request_and_review_id_is_negative()
    {
        Assert.True(DemoGitHubScenario.User.Id < 0);
        Assert.All(Repositories, r => Assert.True(r.Repo.Id < 0, r.Repo.FullName));
        Assert.All(Repositories.SelectMany(r => r.PullRequests), p => Assert.True(p.PullRequest.Id < 0, p.PullRequest.Title));
        Assert.All(
            Repositories.SelectMany(r => r.PullRequests).SelectMany(p => p.Reviews),
            r => Assert.True(r.Id < 0, r.ReviewerLogin));
    }

    [Fact]
    public void Ids_are_unique()
    {
        var pullRequests = Repositories.SelectMany(r => r.PullRequests).ToList();

        Assert.Equal(Repositories.Count, Repositories.Select(r => r.Repo.Id).Distinct().Count());
        Assert.Equal(pullRequests.Count, pullRequests.Select(p => p.PullRequest.Id).Distinct().Count());
        Assert.Equal(pullRequests.Count, pullRequests.Select(p => p.PullRequest.HeadSha).Distinct().Count());
        var reviews = pullRequests.SelectMany(p => p.Reviews).ToList();
        Assert.Equal(reviews.Count, reviews.Select(r => r.Id).Distinct().Count());
    }
}
