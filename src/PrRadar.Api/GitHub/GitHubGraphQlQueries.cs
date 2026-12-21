using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PrRadar.Api.GitHub;

/// <summary>
/// The few things only GitHub's GraphQL API can tell: which review threads are resolved and which comments are
/// hidden, and pull request searches that return their repository in the same request. Knows the queries, paging and errors, but not how requests are
/// sent (<paramref name="send"/> does that), so it can be tested with saved responses.
/// </summary>
public sealed class GitHubGraphQlQueries(Func<string, CancellationToken, Task<GitHubGraphQlResponse>> send)
{
    /// <summary>Pull requests per request. With 100 threads and 100 comments each, this stays far below GitHub's node limit.</summary>
    public const int PullRequestsPerRequest = 50;

    private const string ThreadsPage = "nodes { isResolved } pageInfo { hasNextPage endCursor }";

    private const string CommentsPage = "nodes { isMinimized author { __typename } } pageInfo { hasNextPage endCursor }";

    private const string RepositoryOfPullRequest =
        """
        nodes {
          ... on PullRequest {
            repository {
              databaseId owner { login } name nameWithOwner description isPrivate
              primaryLanguage { name } defaultBranchRef { name } url pushedAt
            }
          }
        }
        """;

    /// <inheritdoc cref="IGitHubApi.GetUnresolvedThreadCountsAsync"/>
    public async Task<IReadOnlyDictionary<int, int>> GetUnresolvedThreadCountsAsync(
        string owner,
        string name,
        IReadOnlyCollection<int> numbers,
        CancellationToken cancellationToken)
    {
        var counts = new Dictionary<int, int>();
        foreach (var batch in numbers.Distinct().Chunk(PullRequestsPerRequest))
        {
            var query = new StringBuilder("query($owner: String!, $name: String!) { repository(owner: $owner, name: $name) {");
            foreach (var number in batch)
            {
                query.Append(
                    CultureInfo.InvariantCulture,
                    $" pr{number}: pullRequest(number: {number}) {{ reviewThreads(first: 100) {{ {ThreadsPage} }} comments(first: 100) {{ {CommentsPage} }} }}");
            }

            query.Append(" } }");

            using var document = await SendAsync(query.ToString(), new { owner, name }, "repository", cancellationToken);
            var repository = document.RootElement.GetProperty("data").GetProperty("repository");
            foreach (var number in batch)
            {
                // Null when this one pull request could not be read; the others are still good.
                if (repository.TryGetProperty($"pr{number}", out var pullRequest)
                    && pullRequest.ValueKind == JsonValueKind.Object)
                {
                    var threads = await CountAsync(
                        owner, name, number, pullRequest, "reviewThreads", ThreadsPage, IsUnresolved, cancellationToken);
                    var comments = await CountAsync(
                        owner, name, number, pullRequest, "comments", CommentsPage, IsOpenComment, cancellationToken);
                    counts[number] = threads + comments;
                }
            }
        }

        return counts;
    }

    /// <inheritdoc cref="IGitHubApi.GetReviewingRepositoriesAsync"/>
    public async Task<IReadOnlyList<GitHubRepo>> GetReviewingRepositoriesAsync(CancellationToken cancellationToken)
    {
        // Replying to a comment on your own pull request counts as reviewing it on GitHub, hence -author:@me.
        const string query =
            $$"""
            query {
              requested: search(type: ISSUE, first: 100, query: "is:pr review-requested:@me -author:@me sort:updated-desc") {
                {{RepositoryOfPullRequest}}
              }
              reviewed: search(type: ISSUE, first: 100, query: "is:pr reviewed-by:@me -author:@me sort:updated-desc") {
                {{RepositoryOfPullRequest}}
              }
            }
            """;

        using var document = await SendAsync(query, new { }, "requested", cancellationToken);
        var data = document.RootElement.GetProperty("data");

        return Nodes(data, "requested")
            .Concat(Nodes(data, "reviewed"))
            .Where(node => node.TryGetProperty("repository", out var repo) && repo.ValueKind == JsonValueKind.Object)
            .Select(node => ToRepo(node.GetProperty("repository")))
            .DistinctBy(repo => repo.Id)
            .ToList();
    }

    /// <inheritdoc cref="IGitHubApi.GetOpenPullRequestsReviewedByAsync"/>
    public async Task<IReadOnlyList<int>> GetOpenPullRequestsReviewedByAsync(
        string owner,
        string name,
        string login,
        CancellationToken cancellationToken)
    {
        const string query =
            """
            query($search: String!, $after: String) {
              search(type: ISSUE, first: 100, query: $search, after: $after) {
                nodes { ... on PullRequest { number } }
                pageInfo { hasNextPage endCursor }
              }
            }
            """;

        var search = $"repo:{owner}/{name} is:pr is:open reviewed-by:{login} -author:{login}";
        var numbers = new List<int>();
        string? after = null;
        do
        {
            using var document = await SendAsync(query, new { search, after }, "search", cancellationToken);
            var data = document.RootElement.GetProperty("data");
            numbers.AddRange(Nodes(data, "search")
                .Where(node => node.TryGetProperty("number", out _))
                .Select(node => node.GetProperty("number").GetInt32()));
            after = NextCursor(data.GetProperty("search"));
        }
        while (after is not null);

        return numbers;
    }

    /// <summary>Counts the matching items of one of a pull request's connections, fetching any further pages.</summary>
    private async Task<int> CountAsync(
        string owner,
        string name,
        int number,
        JsonElement pullRequest,
        string field,
        string page,
        Func<JsonElement, bool> matches,
        CancellationToken cancellationToken)
    {
        var query =
            $$"""
            query($owner: String!, $name: String!, $number: Int!, $after: String) {
              repository(owner: $owner, name: $name) {
                pullRequest(number: $number) { {{field}}(first: 100, after: $after) { {{page}} } }
              }
            }
            """;

        var connection = pullRequest.GetProperty(field);
        var count = connection.GetProperty("nodes").EnumerateArray().Count(matches);
        var after = NextCursor(connection);
        while (after is not null)
        {
            using var document = await SendAsync(query, new { owner, name, number, after }, "repository", cancellationToken);
            var next = document.RootElement.GetProperty("data").GetProperty("repository").GetProperty("pullRequest");
            if (next.ValueKind != JsonValueKind.Object)
            {
                break;
            }

            connection = next.GetProperty(field);
            count += connection.GetProperty("nodes").EnumerateArray().Count(matches);
            after = NextCursor(connection);
        }

        return count;
    }

    /// <summary>
    /// Sends a query and returns the answer once <paramref name="requiredField"/> has data. GraphQL reports most
    /// errors with HTTP 200 and an "errors" list, sometimes next to usable data: then the data is used, for example
    /// when one organization in a search blocks the app.
    /// </summary>
    private async Task<JsonDocument> SendAsync(
        string query,
        object variables,
        string requiredField,
        CancellationToken cancellationToken)
    {
        var response = await send(JsonSerializer.Serialize(new { query, variables }), cancellationToken);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(response.Body);
        }
        catch (JsonException ex)
        {
            throw new GitHubUnavailableException(ex);
        }

        if (HasData(document.RootElement, requiredField))
        {
            return document;
        }

        using (document)
        {
            var errors = ReadErrors(document.RootElement);
            if (errors.Any(e => e.Type is "RATE_LIMITED" or "RATE_LIMIT"))
            {
                throw new GitHubRateLimitException(response.RateLimitResetsAt);
            }

            var inner = new InvalidOperationException(
                errors.Count == 0
                    ? "GitHub's GraphQL API returned no data."
                    : $"GitHub's GraphQL API answered: {string.Join("; ", errors.Select(e => e.Message))}");
            throw errors.Any(e => e.Type == "NOT_FOUND")
                ? new GitHubNotFoundException(inner)
                : new GitHubUnavailableException(inner);
        }
    }

    private static bool HasData(JsonElement root, string field) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty("data", out var data)
        && data.ValueKind == JsonValueKind.Object
        && data.TryGetProperty(field, out var value)
        && value.ValueKind == JsonValueKind.Object;

    private static List<(string? Type, string? Message)> ReadErrors(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty("errors", out var errors)
        && errors.ValueKind == JsonValueKind.Array
            ? errors.EnumerateArray().Select(e => (ReadString(e, "type"), ReadString(e, "message"))).ToList()
            : [];

    /// <summary>The non-null nodes of a connection; none when the connection itself is null.</summary>
    private static IEnumerable<JsonElement> Nodes(JsonElement parent, string field) =>
        parent.TryGetProperty(field, out var connection) && connection.ValueKind == JsonValueKind.Object
            ? connection.GetProperty("nodes").EnumerateArray().Where(node => node.ValueKind == JsonValueKind.Object)
            : [];

    private static bool IsUnresolved(JsonElement thread) => !thread.GetProperty("isResolved").GetBoolean();

    /// <summary>
    /// A conversation comment cannot be resolved, so hiding it on GitHub is how it is dealt with. Bots' reports
    /// (coverage, previews) are not something to answer.
    /// </summary>
    private static bool IsOpenComment(JsonElement comment) =>
        !comment.GetProperty("isMinimized").GetBoolean()
        && !(comment.TryGetProperty("author", out var author)
            && author.ValueKind == JsonValueKind.Object
            && ReadString(author, "__typename") == "Bot");

    private static string? NextCursor(JsonElement connection)
    {
        var pageInfo = connection.GetProperty("pageInfo");
        return pageInfo.GetProperty("hasNextPage").GetBoolean() ? ReadString(pageInfo, "endCursor") : null;
    }

    private static GitHubRepo ToRepo(JsonElement repo) => new(
        repo.GetProperty("databaseId").GetInt64(),
        repo.GetProperty("owner").GetProperty("login").GetString()!,
        repo.GetProperty("name").GetString()!,
        repo.GetProperty("nameWithOwner").GetString()!,
        ReadString(repo, "description"),
        repo.GetProperty("isPrivate").GetBoolean(),
        ReadName(repo, "primaryLanguage"),
        ReadName(repo, "defaultBranchRef") ?? "main", // null only for a repository without commits
        repo.GetProperty("url").GetString()!,
        ReadString(repo, "pushedAt") is { } pushedAt
            ? DateTimeOffset.Parse(pushedAt, CultureInfo.InvariantCulture)
            : null);

    private static string? ReadName(JsonElement parent, string field) =>
        parent.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Object
            ? ReadString(value, "name")
            : null;

    private static string? ReadString(JsonElement parent, string field) =>
        parent.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
