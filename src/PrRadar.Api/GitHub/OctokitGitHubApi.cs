using Octokit;
using Octokit.Internal;
using CheckOutcome = PrRadar.Core.Models.CheckOutcome;

namespace PrRadar.Api.GitHub;

/// <summary>
/// <see cref="IGitHubApi"/> backed by Octokit. Registered as a singleton so every call shares one HTTP connection pool;
/// each call gets its own credentials, so tokens never leak between users.
/// </summary>
public sealed class OctokitGitHubApi : IGitHubApi, IDisposable
{
    private static readonly ProductHeaderValue Product = new("PrRadar");

    // The largest page GitHub allows, so a sync needs as few requests as possible. Octokit's GetAll* methods
    // follow the Link headers and fetch every page.
    private static readonly ApiOptions AllPages = new() { PageSize = 100 };

    // Pull request authors and reviewers can be deleted accounts, which GitHub returns without a user.
    private const string GhostLogin = "ghost";

    private readonly IHttpClient httpClient = new HttpClientAdapter(HttpMessageHandlerFactory.CreateDefault);
    private readonly IJsonSerializer serializer = new SimpleJsonSerializer();

    public Task<GitHubUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken) =>
        CallAsync(async () =>
        {
            var user = await CreateClient(accessToken).User.Current();
            return new GitHubUser(user.Id, user.Login, user.Name, user.AvatarUrl);
        }, cancellationToken);

    public Task<IReadOnlyList<GitHubRepo>> GetRepositoriesAsync(string accessToken, CancellationToken cancellationToken) =>
        CallAsync<IReadOnlyList<GitHubRepo>>(async () =>
        {
            var request = new RepositoryRequest
            {
                Sort = RepositorySort.Pushed,
                Direction = SortDirection.Descending,
            };
            var repos = await CreateClient(accessToken).Repository.GetAllForCurrent(request);

            return repos
                .Select(r => new GitHubRepo(
                    r.Id,
                    r.Owner.Login,
                    r.Name,
                    r.FullName,
                    r.Description,
                    r.Private,
                    r.Language,
                    r.DefaultBranch,
                    r.HtmlUrl,
                    r.PushedAt))
                .ToList();
        }, cancellationToken);

    public Task<IReadOnlyList<GitHubPullRequest>> GetOpenPullRequestsAsync(
        string accessToken,
        long repositoryId,
        CancellationToken cancellationToken) =>
        CallAsync<IReadOnlyList<GitHubPullRequest>>(async () =>
        {
            var request = new PullRequestRequest { State = ItemStateFilter.Open };
            var pulls = await CreateClient(accessToken).PullRequest.GetAllForRepository(repositoryId, request, AllPages);

            return pulls
                .Select(p => new GitHubPullRequest(
                    p.Id,
                    p.Number,
                    p.Title,
                    p.User?.Login ?? GhostLogin,
                    p.User?.AvatarUrl,
                    p.Draft,
                    p.HtmlUrl,
                    p.Base.Ref,
                    p.Head.Ref,
                    p.Head.Sha,
                    p.CreatedAt.ToUniversalTime(),
                    p.UpdatedAt.ToUniversalTime(),
                    (p.RequestedReviewers ?? []).Select(u => u.Login).ToList(),
                    (p.RequestedTeams ?? []).Select(t => t.Slug).ToList(),
                    (p.Labels ?? []).Select(l => l.Name).ToList()))
                .ToList();
        }, cancellationToken);

    public Task<IReadOnlyList<GitHubPullRequestFile>> GetPullRequestFilesAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken) =>
        CallAsync<IReadOnlyList<GitHubPullRequestFile>>(async () =>
        {
            var files = await CreateClient(accessToken).PullRequest.Files(repositoryId, number, AllPages);

            // Only the path and counts are kept: the patch is deliberately dropped here.
            return files
                .Select(f => new GitHubPullRequestFile(
                    f.FileName,
                    string.IsNullOrEmpty(f.PreviousFileName) ? null : f.PreviousFileName,
                    f.Status,
                    f.Additions,
                    f.Deletions))
                .ToList();
        }, cancellationToken);

    public Task<IReadOnlyList<GitHubReview>> GetPullRequestReviewsAsync(
        string accessToken,
        long repositoryId,
        int number,
        CancellationToken cancellationToken) =>
        CallAsync<IReadOnlyList<GitHubReview>>(async () =>
        {
            var reviews = await CreateClient(accessToken).PullRequest.Review.GetAll(repositoryId, number, AllPages);

            var result = new List<GitHubReview>();
            foreach (var review in reviews)
            {
                if (GitHubStateMapper.ToReviewState(review.State.StringValue) is { } state)
                {
                    result.Add(new GitHubReview(
                        review.Id,
                        review.User?.Login ?? GhostLogin,
                        state,
                        review.SubmittedAt.ToUniversalTime()));
                }
            }

            return result;
        }, cancellationToken);

    public Task<IReadOnlyList<GitHubCheck>> GetChecksAsync(
        string accessToken,
        long repositoryId,
        string commitSha,
        CancellationToken cancellationToken) =>
        CallAsync<IReadOnlyList<GitHubCheck>>(async () =>
        {
            var client = CreateClient(accessToken);

            // Check runs (GitHub Actions and most CI apps), latest run per check, every page.
            var runs = await client.Check.Run.GetAllForReference(repositoryId, commitSha, new CheckRunRequest(), AllPages);

            // Commit statuses (older CI integrations). The combined status already holds the latest status per
            // context, up to 100 of them, which is plenty for one commit.
            var combined = await client.Repository.Status.GetCombined(repositoryId, commitSha);

            var checks = runs.CheckRuns
                .Select(r => new GitHubCheck(
                    r.Name,
                    GitHubStateMapper.ToCheckOutcome(r.Status.StringValue, r.Conclusion?.StringValue),
                    r.HtmlUrl ?? r.DetailsUrl,
                    r.CompletedAt?.ToUniversalTime()))
                .ToList();

            checks.AddRange(combined.Statuses.Select(s =>
            {
                var outcome = GitHubStateMapper.ToCheckOutcome(s.State.StringValue);
                return new GitHubCheck(
                    s.Context,
                    outcome,
                    s.TargetUrl,
                    outcome == CheckOutcome.Pending ? null : s.UpdatedAt.ToUniversalTime());
            }));

            return checks;
        }, cancellationToken);

    public void Dispose() => httpClient.Dispose();

    private GitHubClient CreateClient(string accessToken)
    {
        var credentials = new InMemoryCredentialStore(new Credentials(accessToken));
        return new GitHubClient(new Connection(Product, GitHubClient.GitHubApiUrl, credentials, httpClient, serializer));
    }

    private static async Task<T> CallAsync<T>(Func<Task<T>> call, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            // Octokit's methods take no CancellationToken; WaitAsync at least stops us waiting on a cancelled request.
            return await call().WaitAsync(cancellationToken);
        }
        catch (RateLimitExceededException ex)
        {
            throw new GitHubRateLimitException(ex.Reset, ex);
        }
        catch (SecondaryRateLimitExceededException ex)
        {
            throw new GitHubRateLimitException(resetsAt: null, ex);
        }
        catch (AuthorizationException ex)
        {
            throw new GitHubUnauthorizedException(ex);
        }
        catch (NotFoundException ex)
        {
            throw new GitHubNotFoundException(ex);
        }
        catch (ApiException ex)
        {
            throw new GitHubUnavailableException(ex);
        }
        catch (HttpRequestException ex)
        {
            throw new GitHubUnavailableException(ex);
        }
    }
}
