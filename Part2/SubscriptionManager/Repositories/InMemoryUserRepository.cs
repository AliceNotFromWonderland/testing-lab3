using SubscriptionManager.Models;

namespace SubscriptionManager.Repositories;

/// <summary>
/// Хранит пользователей в памяти (для учебного проекта, без базы данных).
/// При перезапуске сервиса данные пропадают. Чтобы перейти на БД, достаточно написать другую
/// реализацию IUserRepository - остальной код менять не нужно.
/// </summary>
public class InMemoryUserRepository : IUserRepository
{
    private readonly Dictionary<string, User> _usersByEmail = new();
    private readonly object _lock = new();

    public bool TryAdd(User user)
    {
        lock (_lock)
        {
            if (_usersByEmail.ContainsKey(user.Email))
                return false;

            _usersByEmail[user.Email] = user;
            return true;
        }
    }

    public User? FindByEmail(string email)
    {
        lock (_lock)
        {
            _usersByEmail.TryGetValue(email, out var user);
            return user;
        }
    }
}
