using System.Globalization;
using System.Security.Claims;

namespace TradingPlatform.Controllers;

public static class UserExtensions
{
    /// <summary>Id of the signed-in user; the only source of a user id in the application.</summary>
    public static int UserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
}
