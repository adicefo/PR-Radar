namespace PrRadar.Tests.Fakes;

/// <summary>A clock that only moves when a test moves it.</summary>
internal sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
