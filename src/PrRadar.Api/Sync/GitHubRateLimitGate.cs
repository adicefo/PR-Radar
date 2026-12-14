using System.Collections.Concurrent;
using PrRadar.Api.GitHub;

namespace PrRadar.Api.Sync;

/// <summary>
/// Remembers which users' tokens hit GitHub's rate limit, and until when. Sync skips those tokens until the limit
/// resets instead of retrying into more 403/429 responses. GitHub's limits are per token, so this is per user.
/// </summary>
public sealed class GitHubRateLimitGate(TimeProvider timeProvider)
{
    /// <summary>How long to wait when GitHub does not say when the limit resets (its secondary limits).</summary>
    public static readonly TimeSpan DefaultBackoff = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<int, DateTimeOffset> blockedUntil = new();

    /// <summary>When the user's token may call GitHub again, or null if it may now.</summary>
    public DateTimeOffset? BlockedUntil(int userId)
    {
        if (blockedUntil.TryGetValue(userId, out var until))
        {
            if (until > timeProvider.GetUtcNow())
            {
                return until;
            }

            blockedUntil.TryRemove(new KeyValuePair<int, DateTimeOffset>(userId, until));
        }

        return null;
    }

    /// <summary>Blocks the user's token until <paramref name="resetsAt"/>, or for <see cref="DefaultBackoff"/>.</summary>
    /// <returns>When the block ends.</returns>
    public DateTimeOffset Block(int userId, DateTimeOffset? resetsAt)
    {
        var now = timeProvider.GetUtcNow();
        var until = resetsAt > now ? resetsAt.Value : now + DefaultBackoff;
        return blockedUntil.AddOrUpdate(userId, until, (_, existing) => existing > until ? existing : until);
    }

    /// <exception cref="GitHubRateLimitException">The user's token is still blocked.</exception>
    public void ThrowIfBlocked(int userId)
    {
        if (BlockedUntil(userId) is { } until)
        {
            throw new GitHubRateLimitException(until);
        }
    }
}
