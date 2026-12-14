namespace PrRadar.Core.Models;

/// <summary>A file changed by a pull request. Only the path and line counts, never the diff itself.</summary>
public sealed record FileChange(string Path, int Additions, int Deletions);
