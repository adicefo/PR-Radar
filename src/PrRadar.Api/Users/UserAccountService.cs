using Microsoft.EntityFrameworkCore;
using PrRadar.Api.GitHub;
using PrRadar.Data;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Users;

public sealed class UserAccountService(
    PrRadarDbContext db,
    GitHubTokenProtector tokenProtector,
    TimeProvider timeProvider) : IUserTokenStore
{
    /// <summary>Creates the user on first sign-in, or refreshes their profile and token on later ones.</summary>
    public async Task<User> UpsertFromGitHubAsync(
        GitHubUser gitHubUser,
        string accessToken,
        string grantedScopes,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var user = await db.Users.SingleOrDefaultAsync(u => u.GitHubId == gitHubUser.Id, cancellationToken);

        if (user is null)
        {
            user = new User
            {
                GitHubId = gitHubUser.Id,
                Login = gitHubUser.Login,
                EncryptedAccessToken = string.Empty,
                GrantedScopes = string.Empty,
                CreatedAt = now,
            };
            db.Users.Add(user);
        }

        user.Login = gitHubUser.Login;
        user.Name = gitHubUser.Name;
        user.AvatarUrl = gitHubUser.AvatarUrl;
        user.EncryptedAccessToken = tokenProtector.Protect(accessToken);
        user.GrantedScopes = grantedScopes;
        user.LastLoginAt = now;

        await db.SaveChangesAsync(cancellationToken);
        return user;
    }

    public Task<User?> FindAsync(int userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public async Task<string?> GetAccessTokenAsync(int userId, CancellationToken cancellationToken)
    {
        var encrypted = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.EncryptedAccessToken)
            .SingleOrDefaultAsync(cancellationToken);

        return encrypted is null ? null : tokenProtector.Unprotect(encrypted);
    }
}
