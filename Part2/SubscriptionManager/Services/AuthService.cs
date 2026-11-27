using System.Security.Cryptography;
using SubscriptionManager.Dtos;
using SubscriptionManager.Infrastructure;
using SubscriptionManager.Models;
using SubscriptionManager.Repositories;

namespace SubscriptionManager.Services;

public interface IAuthService
{
    UserResponse Register(string email, string password);
    LoginResponse Login(string email, string password);
    void Logout(string token);
    Guid? GetUserIdByToken(string token);
}

public class AuthService : IAuthService
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(2);

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _time;
    private readonly ILogger<AuthService> _logger;

    // Выданные токены: токен -> (id пользователя, до какого времени действует).
    // Сервис один и живёт в единственном экземпляре (см. Program.cs), поэтому словарь общий для всех запросов.
    private readonly Dictionary<string, (Guid UserId, DateTime ExpiresAt)> _tokens = new();
    private readonly object _lock = new();

    public AuthService(IUserRepository users, IPasswordHasher hasher, TimeProvider time, ILogger<AuthService> logger)
    {
        _users = users;
        _hasher = hasher;
        _time = time;
        _logger = logger;
    }

    public UserResponse Register(string email, string password)
    {
        email = NormalizeEmail(email);
        CheckPassword(password);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = _hasher.Hash(password),
            CreatedAt = _time.GetUtcNow().UtcDateTime
        };

        if (!_users.TryAdd(user))
            throw new AppException(409, "Пользователь с таким email уже зарегистрирован");

        _logger.LogInformation("Зарегистрирован новый пользователь {UserId}", user.Id);
        return new UserResponse(user.Id, user.Email);
    }

    public LoginResponse Login(string email, string password)
    {
        var user = _users.FindByEmail(NormalizeEmail(email));

        // Одинаковое сообщение для "нет такого email" и "неверный пароль",
        // чтобы нельзя было узнать, зарегистрирован ли email
        if (user == null || !_hasher.Verify(password, user.PasswordHash))
            throw new AppException(401, "Неверный email или пароль");

        string token = Base64UrlToken();
        DateTime expiresAt = _time.GetUtcNow().UtcDateTime + TokenLifetime;

        lock (_lock)
        {
            _tokens[token] = (user.Id, expiresAt);
        }

        return new LoginResponse(token, expiresAt);
    }

    public void Logout(string token)
    {
        lock (_lock)
        {
            _tokens.Remove(token);
        }
    }

    public Guid? GetUserIdByToken(string token)
    {
        lock (_lock)
        {
            if (!_tokens.TryGetValue(token, out var entry))
                return null;

            if (entry.ExpiresAt < _time.GetUtcNow().UtcDateTime)
            {
                _tokens.Remove(token);   // срок вышел
                return null;
            }

            return entry.UserId;
        }
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToLowerInvariant();
    }

    /// <summary>Пароль: минимум 8 символов, есть хотя бы одна буква и одна цифра.</summary>
    private static void CheckPassword(string password)
    {
        if (password.Length < 8)
            throw new AppException(400, "Пароль должен быть не короче 8 символов");

        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new AppException(400, "Пароль должен содержать и буквы, и цифры");
    }

    private static string Base64UrlToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }
}
