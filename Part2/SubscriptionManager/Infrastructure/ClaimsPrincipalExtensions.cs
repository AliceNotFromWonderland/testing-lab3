using System.Security.Claims;

namespace SubscriptionManager.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Id текущего пользователя из токена. Вызывать только в методах с [Authorize].</summary>
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        return Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }
}
