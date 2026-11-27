using SubscriptionManager.Models;

namespace SubscriptionManager.Repositories;

public interface ISubscriptionRepository
{
    void Add(Subscription subscription);

    Subscription? GetById(Guid id);

    List<Subscription> GetByUser(Guid userId);

    void Update(Subscription subscription);

    void Delete(Guid id);
}
