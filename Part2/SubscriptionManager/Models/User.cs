namespace SubscriptionManager.Models;

/// <summary>Сущность 1 из 2: пользователь.</summary>
public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = "";          // хранится в нижнем регистре
    public string PasswordHash { get; set; } = "";   // пароль в открытом виде не хранится
    public DateTime CreatedAt { get; set; }
}
