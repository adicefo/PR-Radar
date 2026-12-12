using System.ComponentModel.DataAnnotations;

namespace PrRadar.Api.Auth;

/// <summary>
/// GitHub OAuth App settings. ClientId and ClientSecret come from user secrets locally
/// and environment variables in deployment (GitHub__ClientId, GitHub__ClientSecret).
/// </summary>
public sealed class GitHubAuthOptions
{
    public const string SectionName = "GitHub";

    [Required(ErrorMessage = "GitHub:ClientId is not set. Run: dotnet user-secrets set \"GitHub:ClientId\" \"<id>\" --project src/PrRadar.Api")]
    public string ClientId { get; set; } = string.Empty;

    [Required(ErrorMessage = "GitHub:ClientSecret is not set. Run: dotnet user-secrets set \"GitHub:ClientSecret\" \"<secret>\" --project src/PrRadar.Api")]
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>OAuth scopes to request. Defaults live in appsettings.json.</summary>
    [MinLength(1, ErrorMessage = "GitHub:Scopes must list at least one scope.")]
    public string[] Scopes { get; set; } = [];
}
