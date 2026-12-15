namespace PrRadar.Data.Entities;

public enum PullRequestState
{
    Open,

    /// <summary>Closed without being merged.</summary>
    Closed,

    Merged,
}
