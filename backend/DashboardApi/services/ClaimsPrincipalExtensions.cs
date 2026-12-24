using System.Globalization;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DashboardApi.Services;

public static class ClaimsPrincipalExtensions
{
    // Id del usuario que hace la petición (claim "sub" del token); null sin sesión válida.
    public static long? GetUserId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var userId)
            ? userId
            : null;
}
