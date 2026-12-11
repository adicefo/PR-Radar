using PrRadar.Api.Endpoints;
using PrRadar.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPrRadarData(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<PrRadarDbContext>("database");

var app = builder.Build();

app.MapHealthEndpoints();

app.Run();
