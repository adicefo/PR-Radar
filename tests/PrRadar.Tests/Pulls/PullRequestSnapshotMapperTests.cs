using PrRadar.Api.Pulls;
using PrRadar.Core.Models;
using static PrRadar.Tests.Data.TestData;

namespace PrRadar.Tests.Pulls;

public sealed class PullRequestSnapshotMapperTests
{
    [Fact]
    public void Maps_what_the_scoring_engine_needs()
    {
        var entity = PullRequest(
            1,
            9,
            ageDays: 2,
            files: [File("src/App.cs", 10, 3)],
            reviews: [Review("bob", ReviewState.Approved, Now)],
            checks: [Check("build", CheckOutcome.Passed)],
            requestedReviewers: ["carol"],
            requestedTeams: ["backend", "qa"]);
        entity.IsDraft = true;

        var snapshot = PullRequestSnapshotMapper.ToSnapshot(entity, "acme");

        Assert.Equal((9, "author", true), (snapshot.Number, snapshot.Author, snapshot.IsDraft));
        Assert.Equal((Now.AddDays(-2), Now.AddDays(-2)), (snapshot.CreatedAt, snapshot.UpdatedAt));
        Assert.Equal([new FileChange("src/App.cs", 10, 3)], snapshot.Files);
        Assert.Equal([new ReviewSnapshot("bob", ReviewState.Approved, Now)], snapshot.Reviews);
        Assert.Equal([new CheckSnapshot("build", CheckOutcome.Passed)], snapshot.Checks);
        Assert.Equal(["carol", "acme/backend", "acme/qa"], snapshot.RequestedReviewers);
    }

    [Fact]
    public void Maps_an_empty_pull_request()
    {
        var snapshot = PullRequestSnapshotMapper.ToSnapshot(PullRequest(1, 1), "acme");

        Assert.Empty(snapshot.Files);
        Assert.Empty(snapshot.Reviews);
        Assert.Empty(snapshot.Checks);
        Assert.Empty(snapshot.RequestedReviewers);
    }
}
