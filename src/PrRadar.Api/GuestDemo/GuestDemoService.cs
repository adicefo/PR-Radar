using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PrRadar.Api.GitHub;
using PrRadar.Api.GitHub.Demo;
using PrRadar.Api.Sync;
using PrRadar.Api.Users;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.GuestDemo;

/// <summary>
/// Creates and removes guest users. A guest is an ordinary user whose stored token is
/// <see cref="DemoGitHubApi.AccessToken"/>, so every GitHub call made for them is answered from the demo data, and
/// every other rule (tracking, visibility, settings) works for them unchanged.
/// </summary>
public sealed class GuestDemoService(
    PrRadarDbContext db,
    GitHubTokenProtector tokenProtector,
    PullRequestSyncService sync,
    DemoGitHubApi demo,
    TimeProvider timeProvider,
    IOptions<GuestDemoOptions> options,
    ILogger<GuestDemoService> logger)
{
    /// <summary>Creates a guest who already tracks the demo repositories, so their first page is full.</summary>
    /// <exception cref="GuestDemoFullException">
    /// <see cref="GuestDemoOptions.MaxActiveGuests"/> guests exist. The check and the insert are not atomic, so
    /// simultaneous requests can overshoot the cap by a few; the cap is a bound, not an exact count.
    /// </exception>
    public async Task<GuestSession> StartAsync(CancellationToken cancellationToken)
    {
        if (await db.Users.CountAsync(u => u.IsGuest, cancellationToken) >= options.Value.MaxActiveGuests)
        {
            logger.LogWarning("Refusing a new guest demo session: {Max} guests already exist", options.Value.MaxActiveGuests);
            throw new GuestDemoFullException();
        }

        var now = timeProvider.GetUtcNow();
        var guest = new User
        {
            GitHubId = NewGuestGitHubId(),
            Login = DemoGitHubScenario.Login,
            Name = "Demo guest",
            IsGuest = true,
            EncryptedAccessToken = tokenProtector.Protect(DemoGitHubApi.AccessToken),
            GrantedScopes = string.Empty,
            CreatedAt = now,
            LastLoginAt = now,
        };
        db.Users.Add(guest);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            foreach (var repo in demo.StarterRepositories)
            {
                try
                {
                    await sync.TrackAndSyncAsync(guest.Id, repo.Owner, repo.Name, cancellationToken);
                }
                catch (Exception ex) when (ex is GitHubNotFoundException or GitHubUnavailableException)
                {
                    // The guest can still track it from the picker; one repository must not stop the session.
                    logger.LogWarning(ex, "Could not track demo repository {Repository} for a new guest", repo.FullName);
                }
            }
        }
        catch
        {
            // No session will start, so nobody owns this guest: delete it now, or it would count towards
            // MaxActiveGuests until the cleanup job removes it.
            await DeleteAbandonedGuestAsync(guest.Id);
            throw;
        }

        logger.LogInformation("Guest demo session started for user {UserId}", guest.Id);
        return new GuestSession(guest.Id, guest.Login, now + options.Value.SessionLength);
    }

    /// <summary>Whether this user still exists and is a guest. A guest's cookie can outlive the guest.</summary>
    public Task<bool> IsActiveGuestAsync(int userId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Id == userId && u.IsGuest, cancellationToken);

    /// <summary>Deletes the user if they are a guest, with their links and settings. Real users are never touched.</summary>
    public async Task EndAsync(int userId, CancellationToken cancellationToken)
    {
        var deleted = await db.Users
            .Where(u => u.Id == userId && u.IsGuest)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            logger.LogInformation("Guest demo session ended for user {UserId}", userId);
        }
    }

    /// <summary>Best effort: a failure here must not hide the error that made the guest abandoned.</summary>
    private async Task DeleteAbandonedGuestAsync(int userId)
    {
        try
        {
            // Not the request's token: the request may be what was cancelled.
            await EndAsync(userId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not delete abandoned guest {UserId}; the cleanup job will", userId);
        }
    }

    /// <summary>
    /// Deletes guests whose session has expired. The demo repositories stay: they hold only made-up data, and the next
    /// guest reuses them.
    /// </summary>
    /// <returns>How many guests were deleted.</returns>
    public Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow() - options.Value.SessionLength;
        return db.Users
            .Where(u => u.IsGuest && u.CreatedAt <= cutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// A random negative id. GitHub's ids are positive and the demo scenario's own are small, so a guest never
    /// matches a real account or the demo-mode user.
    /// </summary>
    private static long NewGuestGitHubId() => -Random.Shared.NextInt64(1_000_000_000_000, long.MaxValue);
}
