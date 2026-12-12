namespace PrRadar.Api.GitHub;

/// <summary>GitHub could not be reached or returned an unexpected error.</summary>
public sealed class GitHubUnavailableException(Exception innerException)
    : Exception("GitHub could not complete the request.", innerException);
