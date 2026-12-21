namespace PrRadar.Api.Pulls;

/// <summary>A failed CI check on a pull request in the ranked list.</summary>
/// <param name="Reason">Why it failed, in a few words; null until the check has been synced again.</param>
public sealed record FailedCheckResponse(string Name, string? Reason, string? DetailsUrl);
