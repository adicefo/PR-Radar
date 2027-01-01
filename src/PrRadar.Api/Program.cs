using System.Text.Json.Serialization;
using PrRadar.Api.Auth;
using PrRadar.Api.Database;
using PrRadar.Api.Endpoints;
using PrRadar.Api.GitHub;
using PrRadar.Api.GitHub.Demo;
using PrRadar.Api.GuestDemo;
using PrRadar.Api.Pulls;
using PrRadar.Api.Repos;
using PrRadar.Api.Settings;
using PrRadar.Api.Sync;
using PrRadar.Api.Users;
using PrRadar.Api.Web;
using PrRadar.Data;

var builder = WebApplication.CreateBuilder(args);

// Enums (risk level, signal, review state, check outcome) are sent as names, not numbers.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Demo mode (development only) shows made-up GitHub data from its own database. See DemoGitHubScenario.
var useDemoGitHub = builder.UseDemoGitHubIfEnabled();

builder.Services.AddPrRadarData(builder.Configuration);
builder.Services.AddDatabaseStartup(builder.Configuration);
builder.Services.AddGitHubApi(useDemoGitHub);
builder.Services.AddUserAccounts();
builder.Services.AddGitHubAuthentication(builder.Configuration);
builder.Services.AddRepos();
builder.Services.AddPullRequestSync(builder.Configuration);
builder.Services.AddScoringSettings();
builder.Services.AddPullRequests();
builder.Services.AddGuestDemo(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<PrRadarDbContext>("database");

var app = builder.Build();

if (useDemoGitHub)
{
    app.Logger.LogWarning("Demo mode is on: GitHub data is made up and stored in its own database");
}

app.UseExceptionHandler();
app.UseWebAppStaticFiles(); // the built React app, when present; before sign-in, which it does not need
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter(); // after sign-in, so limits are per user

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapGuestDemoEndpoints();
app.MapRepoEndpoints();
app.MapPullRequestEndpoints();
app.MapSettingsEndpoints();
app.MapWebAppFallback();

await app.MigrateDatabaseIfEnabledAsync();
await app.RunAsync();

// Lets the tests start the whole app in memory (WebApplicationFactory<Program>).
public partial class Program;
