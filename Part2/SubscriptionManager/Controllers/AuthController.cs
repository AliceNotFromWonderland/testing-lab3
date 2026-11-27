using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SubscriptionManager.Dtos;
using SubscriptionManager.Services;

namespace SubscriptionManager.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth)
    {
        _auth = auth;
    }

    /// <summary>Регистрация: 201, 400 (плохие данные), 409 (email занят).</summary>
    [HttpPost("register")]
    public IActionResult Register(RegisterRequest request)
    {
        var user = _auth.Register(request.Email!, request.Password!);
        return StatusCode(StatusCodes.Status201Created, user);
    }

    /// <summary>Вход: 200 с токеном или 401.</summary>
    [HttpPost("login")]
    public IActionResult Login(LoginRequest request)
    {
        return Ok(_auth.Login(request.Email!, request.Password!));
    }

    /// <summary>Выход: токен перестаёт действовать. 204.</summary>
    [Authorize]
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        string token = Request.Headers.Authorization.ToString().Substring("Bearer ".Length).Trim();
        _auth.Logout(token);
        return NoContent();
    }
}
