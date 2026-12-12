using System.Globalization;
using System.Security.Claims;

namespace PrRadar.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's database id, or null if the claim is missing or malformed.</summary>
    public static int? GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(PrRadarClaimTypes.UserId);
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;
    }
}
