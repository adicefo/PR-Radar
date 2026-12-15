namespace PrRadar.Api.Sync;

public static class SyncServiceCollectionExtensions
{
    public static IServiceCollection AddPullRequestSync(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SyncOptions>()
            .Bind(configuration.GetSection(SyncOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<GitHubRateLimitGate>();
        services.AddSingleton<RepositorySyncLocks>();
        services.AddScoped<PullRequestSyncService>();
        services.AddHostedService<PullRequestSyncWorker>();
        services.AddManualSyncRateLimit();
        return services;
    }
}
