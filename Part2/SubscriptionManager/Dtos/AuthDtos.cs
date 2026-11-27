using System.ComponentModel.DataAnnotations;

namespace SubscriptionManager.Dtos;

public class RegisterRequest
{
    [Required(ErrorMessage = "Укажите email")]
    [EmailAddress(ErrorMessage = "Некорректный формат email")]
    [StringLength(254)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Укажите пароль")]
    [StringLength(100)]
    public string? Password { get; set; }
}

public class LoginRequest
{
    [Required(ErrorMessage = "Укажите email")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Укажите пароль")]
    public string? Password { get; set; }
}

public record UserResponse(Guid Id, string Email);

public record LoginResponse(string Token, DateTime ExpiresAt);
