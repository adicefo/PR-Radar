using PrRadar.Api.Users;

namespace PrRadar.Tests.Fakes;

/// <summary>User id to plain-text token. Users missing from the dictionary have no usable token.</summary>
internal sealed class FakeTokenStore : Dictionary<int, string>, IUserTokenStore
{
    public Task<string?> GetAccessTokenAsync(int userId, CancellationToken cancellationToken) =>
        Task.FromResult(TryGetValue(userId, out var token) ? token : null);
}
