using PrRadar.Api.GitHub.Demo;

namespace PrRadar.Api.GitHub;

public static class GitHubServiceCollectionExtensions
{
    /// <param name="useDemoData">Serve <see cref="DemoGitHubScenario"/> instead of calling GitHub (demo mode).</param>
    public static IServiceCollection AddGitHubApi(this IServiceCollection services, bool useDemoData = false)
    {
        if (useDemoData)
        {
            services.AddSingleton<IGitHubApi, DemoGitHubApi>();
        }
        else
        {
            services.AddSingleton<IGitHubApi, OctokitGitHubApi>();
        }

        services.AddExceptionHandler<GitHubExceptionHandler>();
        services.AddProblemDetails();
        return services;
    }
}
