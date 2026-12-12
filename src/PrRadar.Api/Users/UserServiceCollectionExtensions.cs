namespace PrRadar.Api.Users;

public static class UserServiceCollectionExtensions
{
    public static IServiceCollection AddUserAccounts(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<GitHubTokenProtector>();
        services.AddScoped<UserAccountService>();
        services.AddScoped<IUserTokenStore>(sp => sp.GetRequiredService<UserAccountService>());
        return services;
    }
}
