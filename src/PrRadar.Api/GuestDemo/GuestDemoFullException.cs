namespace PrRadar.Api.GuestDemo;

/// <summary>Too many guest sessions exist at once; a new one cannot start until others end or expire.</summary>
public sealed class GuestDemoFullException() : Exception("The demo is full right now.");
