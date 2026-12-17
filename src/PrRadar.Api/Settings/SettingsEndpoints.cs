using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using PrRadar.Api.Auth;

namespace PrRadar.Api.Settings;

public static class SettingsEndpoints
{
    public static IServiceCollection AddScoringSettings(this IServiceCollection services)
    {
        services.AddScoped<ScoringSettingsService>();
        return services;
    }

    public static IEndpointRouteBuilder MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/settings").WithTags("Settings").RequireAuthorization();

        group.MapGet("", GetSettingsAsync);
        group.MapGet("defaults", GetDefaults);
        group.MapPut("", SaveSettingsAsync);

        return app;
    }

    /// <summary>The signed-in user's scoring settings, or the defaults when they have not saved any.</summary>
    private static async Task<Results<Ok<ScoringSettingsDto>, UnauthorizedHttpResult>> GetSettingsAsync(
        ClaimsPrincipal principal,
        ScoringSettingsService settings,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        var options = await settings.GetOptionsAsync(userId, cancellationToken);
        return TypedResults.Ok(ScoringSettingsService.ToDto(options));
    }

    /// <summary>
    /// The settings a user starts with, so the settings page can offer "reset to defaults". Restoring them is a normal
    /// <c>PUT /api/settings</c>.
    /// </summary>
    private static Ok<ScoringSettingsDto> GetDefaults() => TypedResults.Ok(ScoringSettingsService.DefaultSettings);

    /// <summary>Replaces the signed-in user's scoring settings. 400 with every problem when they are invalid.</summary>
    private static async Task<Results<Ok<ScoringSettingsDto>, ValidationProblem, UnauthorizedHttpResult>> SaveSettingsAsync(
        ScoringSettingsDto request,
        ClaimsPrincipal principal,
        ScoringSettingsService settings,
        CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        var errors = ScoringSettingsService.Validate(request);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["settings"] = [.. errors] },
                title: "The scoring settings are not valid.");
        }

        var options = ScoringSettingsService.ToOptions(request);
        await settings.SaveAsync(userId, options, cancellationToken);
        return TypedResults.Ok(ScoringSettingsService.ToDto(options));
    }
}
