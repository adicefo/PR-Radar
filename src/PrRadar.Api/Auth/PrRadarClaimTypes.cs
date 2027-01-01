namespace PrRadar.Api.Auth;

public static class PrRadarClaimTypes
{
    /// <summary>The PR Radar database id of the signed-in user.</summary>
    public const string UserId = "prradar:user_id";

    /// <summary>Present, with the value "true", only on a guest demo session.</summary>
    public const string Guest = "prradar:guest";
}
