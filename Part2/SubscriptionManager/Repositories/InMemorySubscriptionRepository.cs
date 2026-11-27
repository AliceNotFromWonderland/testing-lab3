using SubscriptionManager.Models;

namespace SubscriptionManager.Repositories;

/// <summary>Хранит подписки в памяти (см. комментарий к InMemoryUserRepository).</summary>
public class InMemorySubscriptionRepository : ISubscriptionRepository
{
    private readonly Dictionary<Guid, Subscription> _items = new();
    private readonly object _lock = new();

    public void Add(Subscription subscription)
    {
        lock (_lock)
        {
            _items[subscription.Id] = subscription;
        }
    }

    public Subscription? GetById(Guid id)
    {
        lock (_lock)
        {
            _items.TryGetValue(id, out var subscription);
            return subscription;
        }
    }

    public List<Subscription> GetByUser(Guid userId)
    {
        lock (_lock)
        {
            return _items.Values.Where(s => s.UserId == userId).ToList();
        }
    }

    public void Update(Subscription subscription)
    {
        lock (_lock)
        {
            _items[subscription.Id] = subscription;
        }
    }

    public void Delete(Guid id)
    {
        lock (_lock)
        {
            _items.Remove(id);
        }
    }
}
