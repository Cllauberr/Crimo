using System.Security.Claims;

namespace Crimo.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetBrokerId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
