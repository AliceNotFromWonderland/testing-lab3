using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using SubscriptionManager.Dtos;
using SubscriptionManager.Services;

namespace SubscriptionManager.Infrastructure;

/// <summary>
/// Проверка заголовка "Authorization: Bearer {токен}".
/// Токен - случайная строка, которую мы выдали при входе (см. AuthService).
/// </summary>
public class TokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Token";

    private readonly IAuthService _auth;

    public TokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IAuthService auth) : base(options, logger, encoder)
    {
        _auth = auth;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(AuthenticateResult.NoResult());

        string token = header.Substring("Bearer ".Length).Trim();
        Guid? userId = _auth.GetUserIdByToken(token);
        if (userId == null)
            return Task.FromResult(AuthenticateResult.Fail("Недействительный токен"));

        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()) }, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    // Что вернуть, если токена нет или он неверный
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        await Response.WriteAsJsonAsync(new ErrorResponse("Требуется авторизация: передайте заголовок Authorization: Bearer <токен>"));
    }
}
