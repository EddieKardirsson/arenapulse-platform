using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ArenaPulse.Api.Common;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal principal, out Guid userId)
    {
        var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        return Guid.TryParse(value, out userId) && userId != Guid.Empty;
    }
}
