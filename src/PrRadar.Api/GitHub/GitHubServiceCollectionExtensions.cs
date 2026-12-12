namespace PrRadar.Api.GitHub;

public static class GitHubServiceCollectionExtensions
{
    public static IServiceCollection AddGitHubApi(this IServiceCollection services)
    {
        services.AddSingleton<IGitHubApi, OctokitGitHubApi>();
        services.AddExceptionHandler<GitHubExceptionHandler>();
        services.AddProblemDetails();
        return services;
    }
}
