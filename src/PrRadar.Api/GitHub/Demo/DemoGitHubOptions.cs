namespace PrRadar.Api.GitHub.Demo;

/// <summary>
/// Demo mode, from the "DemoGitHub" configuration section: PR Radar shows made-up repositories and pull requests
/// instead of calling GitHub, so every scenario can be tried by hand. Development only.
/// </summary>
public sealed class DemoGitHubOptions
{
    public const string SectionName = "DemoGitHub";

    public bool Enabled { get; set; }

    /// <summary>The database demo mode uses instead of the configured one, so demo data never mixes with real data.</summary>
    public string DatabaseName { get; set; } = "prradar_demo";
}
