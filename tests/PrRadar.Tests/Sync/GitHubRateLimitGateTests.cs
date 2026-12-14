using PrRadar.Api.GitHub;
using PrRadar.Api.Sync;
using PrRadar.Tests.Fakes;

namespace PrRadar.Tests.Sync;

public sealed class GitHubRateLimitGateTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Nobody_is_blocked_at_first()
    {
        var gate = new GitHubRateLimitGate(new TestTimeProvider(Start));

        Assert.Null(gate.BlockedUntil(1));
        gate.ThrowIfBlocked(1);
    }

    [Fact]
    public void Blocks_a_user_until_the_reset_time()
    {
        var time = new TestTimeProvider(Start);
        var gate = new GitHubRateLimitGate(time);
        var reset = Start.AddMinutes(10);

        gate.Block(1, reset);

        Assert.Equal(reset, gate.BlockedUntil(1));
        Assert.Null(gate.BlockedUntil(2));
        var error = Assert.Throws<GitHubRateLimitException>(() => gate.ThrowIfBlocked(1));
        Assert.Equal(reset, error.ResetsAt);
    }

    [Fact]
    public void Unblocks_exactly_at_the_reset_time()
    {
        var time = new TestTimeProvider(Start);
        var gate = new GitHubRateLimitGate(time);
        gate.Block(1, Start.AddMinutes(10));

        time.Now = Start.AddMinutes(10).AddTicks(-1);
        Assert.NotNull(gate.BlockedUntil(1));

        time.Now = Start.AddMinutes(10);
        Assert.Null(gate.BlockedUntil(1));
    }

    [Fact]
    public void Uses_the_default_backoff_when_GitHub_gives_no_reset_time_or_one_in_the_past()
    {
        var gate = new GitHubRateLimitGate(new TestTimeProvider(Start));

        Assert.Equal(Start + GitHubRateLimitGate.DefaultBackoff, gate.Block(1, resetsAt: null));
        Assert.Equal(Start + GitHubRateLimitGate.DefaultBackoff, gate.Block(2, Start.AddMinutes(-5)));
    }

    [Fact]
    public void Never_shortens_an_existing_block()
    {
        var gate = new GitHubRateLimitGate(new TestTimeProvider(Start));

        gate.Block(1, Start.AddMinutes(30));
        var until = gate.Block(1, resetsAt: null);

        Assert.Equal(Start.AddMinutes(30), until);
        Assert.Equal(Start.AddMinutes(30), gate.BlockedUntil(1));
    }
}
