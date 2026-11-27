using SubscriptionManager.Models;

namespace SubscriptionManager.Repositories;

public interface IUserRepository
{
    /// <summary>Добавляет пользователя. Возвращает false, если такой email уже занят.</summary>
    bool TryAdd(User user);

    User? FindByEmail(string email);
}
