namespace PrRadar.Api.GuestDemo;

/// <summary>Whether visitors can try the demo without GitHub, and how long a guest session lasts.</summary>
public sealed record GuestDemoStatusResponse(bool Enabled, int SessionHours);
