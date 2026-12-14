namespace PrRadar.Api.GitHub;

/// <summary>
/// GitHub answered 404. For a private repository this also means the token's user has no access (any more):
/// GitHub hides private repositories instead of answering 403.
/// </summary>
public sealed class GitHubNotFoundException(Exception? innerException = null)
    : Exception("GitHub could not find the resource, or the user has no access to it.", innerException);
