namespace PrRadar.Data.Entities;

/// <summary>A file a pull request changes: its path and line counts only, never its contents or patch.</summary>
public sealed class PullRequestFile
{
    public long Id { get; set; }

    public int PullRequestId { get; set; }

    public required string Path { get; set; }

    /// <summary>The path before a rename, if the file was renamed.</summary>
    public string? PreviousPath { get; set; }

    /// <summary>GitHub's file status: added, modified, removed, renamed, copied, changed or unchanged.</summary>
    public required string Status { get; set; }

    public int Additions { get; set; }

    public int Deletions { get; set; }
}
