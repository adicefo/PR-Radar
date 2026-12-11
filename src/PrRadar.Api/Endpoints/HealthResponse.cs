namespace PrRadar.Api.Endpoints;

public sealed record HealthResponse(string Status, IReadOnlyDictionary<string, string> Checks);
