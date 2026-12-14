using PrRadar.Api.Auth;
using PrRadar.Api.Endpoints;
using PrRadar.Api.GitHub;
using PrRadar.Api.Repos;
using PrRadar.Api.Sync;
using PrRadar.Api.Users;
using PrRadar.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPrRadarData(builder.Configuration);
builder.Services.AddGitHubApi();
builder.Services.AddUserAccounts();
builder.Services.AddGitHubAuthentication(builder.Configuration);
builder.Services.AddRepos();
builder.Services.AddPullRequestSync(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<PrRadarDbContext>("database");

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapRepoEndpoints();

app.Run();
