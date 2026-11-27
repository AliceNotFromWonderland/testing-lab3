using SubscriptionManager.Dtos;
using SubscriptionManager.Infrastructure;
using SubscriptionManager.Models;
using SubscriptionManager.Repositories;

namespace SubscriptionManager.Services;

public interface ISubscriptionService
{
    SubscriptionResponse Create(Guid userId, SubscriptionRequest request);
    List<SubscriptionResponse> GetAll(Guid userId, SubscriptionStatus? status);
    SubscriptionResponse Get(Guid userId, Guid id);
    SubscriptionResponse Update(Guid userId, Guid id, SubscriptionRequest request);
    SubscriptionResponse ChangeStatus(Guid userId, Guid id, SubscriptionStatus newStatus);
    void Delete(Guid userId, Guid id);
}

public class SubscriptionService : ISubscriptionService
{
    private readonly ISubscriptionRepository _repository;
    private readonly TimeProvider _time;

    public SubscriptionService(ISubscriptionRepository repository, TimeProvider time)
    {
        _repository = repository;
        _time = time;
    }

    public SubscriptionResponse Create(Guid userId, SubscriptionRequest request)
    {
        CheckStartDate(request.StartDate!.Value);

        var subscription = new Subscription
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = request.Name!.Trim(),
            Price = request.Price!.Value,
            Period = request.Period!.Value,
            StartDate = request.StartDate.Value,
            Status = SubscriptionStatus.Active,
            Comment = request.Comment,
            CreatedAt = _time.GetUtcNow().UtcDateTime
        };

        _repository.Add(subscription);
        return ToResponse(subscription);
    }

    public List<SubscriptionResponse> GetAll(Guid userId, SubscriptionStatus? status)
    {
        var items = _repository.GetByUser(userId);

        if (status != null)
            items = items.Where(s => s.Status == status.Value).ToList();

        return items
            .OrderBy(s => s.Name)
            .Select(ToResponse)
            .ToList();
    }

    public SubscriptionResponse Get(Guid userId, Guid id)
    {
        return ToResponse(GetOwned(userId, id));
    }

    public SubscriptionResponse Update(Guid userId, Guid id, SubscriptionRequest request)
    {
        var subscription = GetOwned(userId, id);

        if (subscription.Status == SubscriptionStatus.Cancelled)
            throw new AppException(400, "Отменённую подписку нельзя редактировать");

        CheckStartDate(request.StartDate!.Value);

        subscription.Name = request.Name!.Trim();
        subscription.Price = request.Price!.Value;
        subscription.Period = request.Period!.Value;
        subscription.StartDate = request.StartDate.Value;
        subscription.Comment = request.Comment;

        _repository.Update(subscription);
        return ToResponse(subscription);
    }

    public SubscriptionResponse ChangeStatus(Guid userId, Guid id, SubscriptionStatus newStatus)
    {
        var subscription = GetOwned(userId, id);

        if (subscription.Status == SubscriptionStatus.Cancelled && newStatus != SubscriptionStatus.Cancelled)
            throw new AppException(400, "Отменённую подписку нельзя возобновить, создайте новую");

        if (newStatus == SubscriptionStatus.Cancelled && subscription.Status != SubscriptionStatus.Cancelled)
            subscription.EndDate = Today();   // после этой даты списаний больше не будет

        subscription.Status = newStatus;

        _repository.Update(subscription);
        return ToResponse(subscription);
    }

    public void Delete(Guid userId, Guid id)
    {
        var subscription = GetOwned(userId, id);
        _repository.Delete(subscription.Id);
    }

    // ---------------------------------------------------------------

    /// <summary>
    /// Находит подписку и проверяет, что она принадлежит пользователю.
    /// Чужая подписка и несуществующая дают одинаковый ответ 404,
    /// чтобы нельзя было узнать, что чужой id существует.
    /// </summary>
    private Subscription GetOwned(Guid userId, Guid id)
    {
        var subscription = _repository.GetById(id);

        if (subscription == null || subscription.UserId != userId)
            throw new AppException(404, "Подписка не найдена");

        return subscription;
    }

    private static void CheckStartDate(DateOnly startDate)
    {
        if (startDate.Year < 2000 || startDate.Year > 2100)
            throw new AppException(400, "Дата начала должна быть между 2000 и 2100 годом");
    }

    private DateOnly Today()
    {
        return DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
    }

    private SubscriptionResponse ToResponse(Subscription s)
    {
        return new SubscriptionResponse(
            s.Id, s.Name, s.Price, s.Period, s.StartDate, s.EndDate, s.Status, s.Comment,
            PaymentCalendar.NextChargeDate(s, Today()));
    }
}
