using PrRadar.Api.GitHub;
using PrRadar.Api.GitHub.Demo;
using PrRadar.Tests.Fakes;

namespace PrRadar.Tests.GitHub.Demo;

public sealed class GuestDemoGitHubApiTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeGitHubApi gitHub = new();
    private readonly GuestDemoGitHubApi api;

    public GuestDemoGitHubApiTests()
    {
        api = new GuestDemoGitHubApi(gitHub, new DemoGitHubApi(new TestTimeProvider(Start)));
    }

    [Fact]
    public async Task The_guest_token_is_answered_from_the_demo_data_and_never_sent_to_GitHub()
    {
        var repos = await api.GetRepositoriesAsync(DemoGitHubApi.AccessToken, CancellationToken.None);

        Assert.Contains(repos, r => r.FullName == "demo-user/payments-api");
        Assert.Empty(gitHub.Calls);
    }

    [Fact]
    public async Task Every_other_token_goes_to_GitHub()
    {
        gitHub.Repos.Add(new GitHubRepo(7, "octo", "real", "octo/real", null, false, null, "main", "https://github.com/octo/real", null));

        var repos = await api.GetRepositoriesAsync("gho_real_token", CancellationToken.None);

        Assert.Equal(["octo/real"], repos.Select(r => r.FullName));
        Assert.Equal(["gho_real_token"], gitHub.TokensUsed);
    }

    [Theory]
    [InlineData("PRRADAR-GUEST-DEMO")]
    [InlineData("prradar-guest-demo ")]
    [InlineData("")]
    public async Task Only_the_exact_guest_token_reaches_the_demo_data(string token)
    {
        await api.GetRepositoriesAsync(token, CancellationToken.None);

        Assert.Equal([token], gitHub.TokensUsed);
    }
}
