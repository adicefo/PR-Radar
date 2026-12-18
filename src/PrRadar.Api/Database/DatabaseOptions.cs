namespace PrRadar.Api.Database;

/// <summary>Database startup settings, from the "Database" configuration section.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Applies pending EF Core migrations before the app starts serving requests. Off by default, so local
    /// development keeps using <c>dotnet ef database update</c>; the Docker image turns it on.
    /// </summary>
    public bool MigrateOnStartup { get; set; }
}
