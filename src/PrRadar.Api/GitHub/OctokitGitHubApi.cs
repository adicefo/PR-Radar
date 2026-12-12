using Octokit;
using Octokit.Internal;

namespace PrRadar.Api.GitHub;

/// <summary>
/// <see cref="IGitHubApi"/> backed by Octokit. Registered as a singleton so every call shares one HTTP connection pool;
/// each call gets its own credentials, so tokens never leak between users.
/// </summary>
public sealed class OctokitGitHubApi : IGitHubApi, IDisposable
{
    private static readonly ProductHeaderValue Product = new("PrRadar");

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
