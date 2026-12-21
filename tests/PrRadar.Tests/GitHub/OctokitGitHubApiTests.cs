using System.Net;
using System.Text;
using PrRadar.Api.GitHub;
using PrRadar.Core.Models;

namespace PrRadar.Tests.GitHub;

/// <summary>Runs the real Octokit client against canned HTTP answers, never against GitHub.</summary>
public sealed class OctokitGitHubApiTests
{
    [Fact]
    public async Task Sends_GraphQL_queries_with_the_users_token_and_reads_the_answer()
    {
        var handler = new StubHandler(_ =>
            (HttpStatusCode.OK, """{ "data": { "search": { "nodes": [{ "number": 4 }], "pageInfo": { "hasNextPage": false, "endCursor": null } } } }"""));
        using var api = new OctokitGitHubApi(() => handler);

        var numbers = await api.GetOpenPullRequestsReviewedByAsync("token-1", "acme", "api", "alice", CancellationToken.None);

        Assert.Equal([4], numbers);
        var (method, uri, authorization, body) = Assert.Single(handler.Requests);
        Assert.Equal((HttpMethod.Post, "https://api.github.com/graphql"), (method, uri));
        Assert.Contains("token-1", authorization);
        Assert.StartsWith("""{"query":""", body);
    }

    [Fact]
    public async Task Reports_a_rejected_token_on_a_GraphQL_query()
    {
        var handler = new StubHandler(_ => (HttpStatusCode.Unauthorized, """{ "message": "Bad credentials" }"""));
        using var api = new OctokitGitHubApi(() => handler);

        await Assert.ThrowsAsync<GitHubUnauthorizedException>(
            () => api.GetReviewingRepositoriesAsync("revoked", CancellationToken.None));
    }

    [Fact]
    public async Task Reads_why_checks_failed()
    {
        var handler = new StubHandler(uri => (HttpStatusCode.OK, uri.Contains("check-runs")
            ? """
              { "total_count": 3, "check_runs": [
                { "id": 1, "name": "build", "status": "completed", "conclusion": "timed_out", "output": { "title": null, "annotations_count": 0 } },
                { "id": 2, "name": "test", "status": "completed", "conclusion": "failure", "output": { "title": "3 tests failed", "summary": "secret code", "annotations_count": 0 } },
                { "id": 3, "name": "lint", "status": "completed", "conclusion": "success", "output": { "title": "All good", "annotations_count": 0 } }
              ] }
              """
            : """
              { "state": "failure", "sha": "abc", "total_count": 1, "statuses": [
                { "id": 9, "context": "coverage", "state": "failure", "description": "Coverage dropped", "created_at": "2026-12-01T10:00:00Z", "updated_at": "2026-12-01T10:00:00Z" }
              ] }
              """));
        using var api = new OctokitGitHubApi(() => handler);

        var checks = await api.GetChecksAsync("token-1", 1, "abc", CancellationToken.None);

        Assert.Equal(
            [
                ("build", CheckOutcome.Failed, "Timed out"),
                ("test", CheckOutcome.Failed, "Failed: 3 tests failed"),
                ("lint", CheckOutcome.Passed, null),
                ("coverage", CheckOutcome.Failed, "Coverage dropped"),
            ],
            checks.Select(c => (c.Name, c.Outcome, c.FailureReason)));
    }

    private sealed class StubHandler(Func<string, (HttpStatusCode Status, string Json)> answer) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Uri, string Authorization, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!.ToString();
            Requests.Add((
                request.Method,
                uri,
                string.Join(' ', request.Headers.GetValues("Authorization")),
                request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));

            var (status, json) = answer(uri);
            return new HttpResponseMessage(status)
            {
                RequestMessage = request,
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }
    }
}
