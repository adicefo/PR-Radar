using PrRadar.Api.GitHub.Demo;

namespace PrRadar.Api.GitHub;

public static class GitHubServiceCollectionExtensions
{
    /// <param name="useDemoData">Serve <see cref="DemoGitHubScenario"/> instead of calling GitHub (demo mode).</param>
    public static IServiceCollection AddGitHubApi(this IServiceCollection services, bool useDemoData = false)
    {
        services.AddSingleton<DemoGitHubApi>();
        if (useDemoData)
        {
            services.AddSingleton<IGitHubApi>(sp => sp.GetRequiredService<DemoGitHubApi>());
        }
        else
        {
            // Real GitHub, except for guest demo users, whose calls are answered from the demo data.
            services.AddSingleton<OctokitGitHubApi>();
            services.AddSingleton<IGitHubApi>(sp => new GuestDemoGitHubApi(
                sp.GetRequiredService<OctokitGitHubApi>(),
                sp.GetRequiredService<DemoGitHubApi>()));
        }

        services.AddExceptionHandler<GitHubExceptionHandler>();
        services.AddProblemDetails();
        return services;
    }
}
