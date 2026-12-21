using System.Text.Json;
using PrRadar.Api.GitHub;

namespace PrRadar.Tests.GitHub;

public sealed class GitHubGraphQlQueriesTests
{
    private readonly List<JsonElement> requests = [];
    private readonly Queue<GitHubGraphQlResponse> responses = [];

    [Fact]
    public async Task Counts_unresolved_threads_per_pull_request_and_skips_ones_GitHub_cannot_find()
    {
        Answer("""
            {
              "data": { "repository": {
                "pr1": { "reviewThreads": { "nodes": [{ "isResolved": false }, { "isResolved": true }, { "isResolved": false }], "pageInfo": { "hasNextPage": false, "endCursor": "x" } }, "comments": { "nodes": [], "pageInfo": { "hasNextPage": false, "endCursor": null } } },
                "pr2": { "reviewThreads": { "nodes": [], "pageInfo": { "hasNextPage": false, "endCursor": null } }, "comments": { "nodes": [], "pageInfo": { "hasNextPage": false, "endCursor": null } } },
                "pr3": null
              } },
              "errors": [{ "type": "NOT_FOUND", "message": "Could not resolve to a PullRequest" }]
            }
            """);

        var counts = await Queries().GetUnresolvedThreadCountsAsync("acme", "api", [1, 2, 3], CancellationToken.None);

        Assert.Equal(new Dictionary<int, int> { [1] = 2, [2] = 0 }, counts);
        Assert.Equal("acme", Assert.Single(requests).GetProperty("variables").GetProperty("owner").GetString());
    }

    [Fact]
    public async Task Follows_the_pages_of_a_pull_request_with_many_threads()
    {
        Answer("""{ "data": { "repository": { "pr7": { "reviewThreads": { "nodes": [{ "isResolved": false }], "pageInfo": { "hasNextPage": true, "endCursor": "c1" } }, "comments": { "nodes": [], "pageInfo": { "hasNextPage": false, "endCursor": null } } } } } }""");
        Answer("""{ "data": { "repository": { "pullRequest": { "reviewThreads": { "nodes": [{ "isResolved": false }, { "isResolved": true }], "pageInfo": { "hasNextPage": false, "endCursor": "c2" } } } } } }""");

        var counts = await Queries().GetUnresolvedThreadCountsAsync("acme", "api", [7], CancellationToken.None);

        Assert.Equal(2, counts[7]);
        Assert.Equal("c1", requests[1].GetProperty("variables").GetProperty("after").GetString());
    }

    [Fact]
    public async Task Counts_conversation_comments_that_are_not_hidden_or_from_bots()
    {
        Answer("""
            {
              "data": { "repository": { "pr6": {
                "reviewThreads": { "nodes": [{ "isResolved": false }], "pageInfo": { "hasNextPage": false, "endCursor": null } },
                "comments": { "nodes": [
                  { "isMinimized": false, "author": { "__typename": "User" } },
                  { "isMinimized": false, "author": null },
                  { "isMinimized": true, "author": { "__typename": "User" } },
                  { "isMinimized": false, "author": { "__typename": "Bot" } }
                ], "pageInfo": { "hasNextPage": true, "endCursor": "c1" } }
              } } }
            }
            """);
        Answer("""{ "data": { "repository": { "pullRequest": { "comments": { "nodes": [{ "isMinimized": false, "author": { "__typename": "User" } }], "pageInfo": { "hasNextPage": false, "endCursor": "c2" } } } } } }""");

        var counts = await Queries().GetUnresolvedThreadCountsAsync("acme", "api", [6], CancellationToken.None);

        // One thread, two open comments on the first page (a deleted author still counts) and one on the second.
        Assert.Equal(4, counts[6]);
        Assert.Contains("comments(first: 100, after: $after)", requests[1].GetProperty("query").GetString());
        Assert.Equal("c1", requests[1].GetProperty("variables").GetProperty("after").GetString());
    }

    [Fact]
    public async Task Asks_for_fifty_pull_requests_per_request()
    {
        Answer("""{ "data": { "repository": {} } }""");
        Answer("""{ "data": { "repository": {} } }""");

        await Queries().GetUnresolvedThreadCountsAsync("acme", "api", Enumerable.Range(1, 51).ToList(), CancellationToken.None);

        Assert.Equal(2, requests.Count);
        Assert.Contains("pr50:", requests[0].GetProperty("query").GetString());
        Assert.Contains("pr51:", requests[1].GetProperty("query").GetString());
    }

    [Fact]
    public async Task Sends_nothing_when_there_are_no_pull_requests()
    {
        Assert.Empty(await Queries().GetUnresolvedThreadCountsAsync("acme", "api", [], CancellationToken.None));
        Assert.Empty(requests);
    }

    [Fact]
    public async Task Finds_each_reviewed_repository_once()
    {
        const string api = """{ "repository": { "databaseId": 7, "owner": { "login": "acme" }, "name": "api", "nameWithOwner": "acme/api", "description": null, "isPrivate": false, "primaryLanguage": { "name": "C#" }, "defaultBranchRef": { "name": "main" }, "url": "https://github.com/acme/api", "pushedAt": "2026-12-01T10:00:00Z" } }""";
        const string web = """{ "repository": { "databaseId": 8, "owner": { "login": "acme" }, "name": "web", "nameWithOwner": "acme/web", "description": "Site", "isPrivate": true, "primaryLanguage": null, "defaultBranchRef": null, "url": "https://github.com/acme/web", "pushedAt": null } }""";
        Answer($$"""{ "data": { "requested": { "nodes": [{{api}}, null, {}] }, "reviewed": { "nodes": [{{web}}, {{api}}] } } }""");

        var repos = await Queries().GetReviewingRepositoriesAsync(CancellationToken.None);

        Assert.Equal(
            [
                new GitHubRepo(7, "acme", "api", "acme/api", null, false, "C#", "main", "https://github.com/acme/api", new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero)),
                new GitHubRepo(8, "acme", "web", "acme/web", "Site", true, null, "main", "https://github.com/acme/web", null),
            ],
            repos);
    }

    [Fact]
    public async Task Pages_through_the_pull_requests_someone_reviewed()
    {
        Answer("""{ "data": { "search": { "nodes": [{ "number": 1 }], "pageInfo": { "hasNextPage": true, "endCursor": "c1" } } } }""");
        Answer("""{ "data": { "search": { "nodes": [{ "number": 5 }], "pageInfo": { "hasNextPage": false, "endCursor": null } } } }""");

        var numbers = await Queries().GetOpenPullRequestsReviewedByAsync("acme", "api", "alice", CancellationToken.None);

        Assert.Equal([1, 5], numbers);
        Assert.Equal(
            "repo:acme/api is:pr is:open reviewed-by:alice -author:alice",
            requests[0].GetProperty("variables").GetProperty("search").GetString());
    }

    [Fact]
    public async Task Reports_a_rate_limit_that_arrives_as_a_successful_response()
    {
        var resetsAt = new DateTimeOffset(2026, 12, 21, 13, 0, 0, TimeSpan.Zero);
        responses.Enqueue(new("""{ "errors": [{ "type": "RATE_LIMITED", "message": "API rate limit exceeded" }] }""", resetsAt));

        var error = await Assert.ThrowsAsync<GitHubRateLimitException>(
            () => Queries().GetReviewingRepositoriesAsync(CancellationToken.None));

        Assert.Equal(resetsAt, error.ResetsAt);
    }

    [Fact]
    public async Task Reports_a_repository_GitHub_cannot_find()
    {
        Answer("""{ "data": { "repository": null }, "errors": [{ "type": "NOT_FOUND", "message": "Could not resolve to a Repository" }] }""");

        await Assert.ThrowsAsync<GitHubNotFoundException>(
            () => Queries().GetUnresolvedThreadCountsAsync("acme", "gone", [1], CancellationToken.None));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>Unicorn!</html>")]
    [InlineData("""{ "data": null }""")]
    [InlineData("""{ "errors": [{ "message": "Something went wrong" }] }""")]
    public async Task Treats_any_other_answer_without_data_as_GitHub_being_unavailable(string body)
    {
        Answer(body);

        await Assert.ThrowsAsync<GitHubUnavailableException>(
            () => Queries().GetReviewingRepositoriesAsync(CancellationToken.None));
    }

    private void Answer(string body) => responses.Enqueue(new GitHubGraphQlResponse(body, null));

    private GitHubGraphQlQueries Queries() => new((request, _) =>
    {
        requests.Add(JsonDocument.Parse(request).RootElement);
        return Task.FromResult(responses.Dequeue());
    });
}
