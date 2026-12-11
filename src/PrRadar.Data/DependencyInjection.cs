using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PrRadar.Data;

public static class DependencyInjection
{
    public const string ConnectionStringName = "PrRadar";

    public static IServiceCollection AddPrRadarData(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContext<PrRadarDbContext>(options => options.UseNpgsql(connectionString));

        return services;
    }
}
