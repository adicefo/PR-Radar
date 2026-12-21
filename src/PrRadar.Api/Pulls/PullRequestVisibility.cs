using System.Linq.Expressions;
using PrRadar.Data.Entities;

namespace PrRadar.Api.Pulls;

/// <summary>
/// The one rule for which stored pull requests a user may see. Every query that returns or counts pull requests
/// for a user must use it.
/// </summary>
public static class PullRequestVisibility
{
    /// <summary>
    /// Pull requests in repositories the user tracks. Where they are only a reviewer
    /// (<see cref="TrackedRepositoryUser.ReviewerOnly"/>), just the ones by others that they were asked to review
    /// or have reviewed. GitHub logins ignore case.
    /// </summary>
    public static Expression<Func<PullRequest, bool>> For(int userId) => p =>
        p.TrackedRepository.Users.Any(u =>
            u.UserId == userId
            && (!u.ReviewerOnly
                || (p.AuthorLogin.ToLower() != u.User.Login.ToLower()
                    && (p.RequestedReviewers.Any(r => r.ToLower() == u.User.Login.ToLower())
                        || p.Reviews.Any(r => r.ReviewerLogin.ToLower() == u.User.Login.ToLower())))));
}
