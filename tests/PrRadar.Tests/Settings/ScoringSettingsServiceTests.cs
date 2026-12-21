using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PrRadar.Api.Settings;
using PrRadar.Core.Scoring;
using PrRadar.Data;
using PrRadar.Tests.Data;
using PrRadar.Tests.Fakes;
using static PrRadar.Tests.Data.TestData;

namespace PrRadar.Tests.Settings;

[Collection(PostgresCollection.Name)]
public sealed class ScoringSettingsServiceTests(PostgresFixture postgres) : IAsyncLifetime
{
    private readonly List<PrRadarDbContext> contexts = [];
    private readonly TestTimeProvider time = new(Now);
    private string connectionString = string.Empty;

    public async Task InitializeAsync() => connectionString = await postgres.CreateDatabaseAsync();

    public async Task DisposeAsync()
    {
        foreach (var context in contexts)
        {
            await context.DisposeAsync();
        }
    }

    [Fact]
    public async Task A_user_without_saved_settings_gets_the_defaults()
    {
        var alice = await AddUserAsync(Db(), "alice");

        Assert.Same(ScoringOptions.Default, await Service().GetOptionsAsync(alice, CancellationToken.None));
    }

    [Fact]
    public async Task Saved_settings_are_read_back_for_that_user_only()
    {
        var alice = await AddUserAsync(Db(), "alice");
        var bob = await AddUserAsync(Db(), "bob");
        var custom = Custom();

        await Service().SaveAsync(alice, custom, CancellationToken.None);

        AssertSameOptions(custom, await Service().GetOptionsAsync(alice, CancellationToken.None));
        Assert.Same(ScoringOptions.Default, await Service().GetOptionsAsync(bob, CancellationToken.None));
        Assert.Equal(Now, (await Db().ScoringSettings.SingleAsync()).UpdatedAt);
    }

    [Fact]
    public async Task Saving_again_replaces_the_previous_settings()
    {
        var alice = await AddUserAsync(Db(), "alice");
        await Service().SaveAsync(alice, Custom(), CancellationToken.None);
        var second = ScoringOptions.Default with { StaleAfterDays = 30, RiskyFilePatterns = [] };
        time.Now = Now.AddHours(1);

        await Service().SaveAsync(alice, second, CancellationToken.None);

        AssertSameOptions(second, await Service().GetOptionsAsync(alice, CancellationToken.None));
        var row = await Db().ScoringSettings.SingleAsync();
        Assert.Equal(Now.AddHours(1), row.UpdatedAt);
    }

    [Fact]
    public async Task Refuses_to_save_invalid_settings()
    {
        var alice = await AddUserAsync(Db(), "alice");
        var invalid = ScoringOptions.Default with { StaleAfterDays = 0 };

        await Assert.ThrowsAsync<ArgumentException>(() => Service().SaveAsync(alice, invalid, CancellationToken.None));
        Assert.False(await Db().ScoringSettings.AnyAsync());
    }

    [Fact]
    public async Task Falls_back_to_the_defaults_when_the_stored_settings_are_invalid()
    {
        var alice = await AddUserAsync(Db(), "alice");
        await Service().SaveAsync(alice, Custom(), CancellationToken.None);
        await Db().ScoringSettings.ExecuteUpdateAsync(s => s.SetProperty(r => r.HighRiskThreshold, 500));

        Assert.Same(ScoringOptions.Default, await Service().GetOptionsAsync(alice, CancellationToken.None));
    }

    [Fact]
    public async Task Settings_are_deleted_with_their_user()
    {
        var alice = await AddUserAsync(Db(), "alice");
        await Service().SaveAsync(alice, Custom(), CancellationToken.None);

        await Db().Users.Where(u => u.Id == alice).ExecuteDeleteAsync();

        Assert.False(await Db().ScoringSettings.AnyAsync());
    }

    private static ScoringOptions Custom() => new()
    {
        Weights = new SignalWeights { Size = 10, Staleness = 30, RiskyFiles = 35, ReviewState = 5, CiStatus = 10, TestCoverage = 5, UnresolvedComments = 5 },
        RiskyFilePatterns = ["infra/", "*.tf"],
        TestFilePatterns = ["spec/"],
        SourceFilePatterns = ["*.rb"],
        StaleAfterDays = 3,
        LargeChangeLines = 500,
        LargeChangeFiles = 20,
        MediumRiskThreshold = 20,
        HighRiskThreshold = 50,
    };

    private static void AssertSameOptions(ScoringOptions expected, ScoringOptions actual)
    {
        // Records compare lists by reference, so compare the JSON-shaped DTOs field by field instead.
        var e = ScoringSettingsService.ToDto(expected);
        var a = ScoringSettingsService.ToDto(actual);
        Assert.Equal(e.Weights, a.Weights);
        Assert.Equal(e.RiskyFilePatterns, a.RiskyFilePatterns);
        Assert.Equal(e.TestFilePatterns, a.TestFilePatterns);
        Assert.Equal(e.SourceFilePatterns, a.SourceFilePatterns);
        Assert.Equal(
            (e.StaleAfterDays, e.LargeChangeLines, e.LargeChangeFiles, e.MediumRiskThreshold, e.HighRiskThreshold),
            (a.StaleAfterDays, a.LargeChangeLines, a.LargeChangeFiles, a.MediumRiskThreshold, a.HighRiskThreshold));
    }

    private ScoringSettingsService Service() => new(Db(), time, NullLogger<ScoringSettingsService>.Instance);

    private PrRadarDbContext Db()
    {
        var context = PostgresFixture.CreateContext(connectionString);
        contexts.Add(context);
        return context;
    }
}
