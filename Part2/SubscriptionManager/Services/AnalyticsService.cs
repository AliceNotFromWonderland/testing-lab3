using SubscriptionManager.Dtos;
using SubscriptionManager.Infrastructure;
using SubscriptionManager.Repositories;

namespace SubscriptionManager.Services;

public interface IAnalyticsService
{
    ExpensesResponse GetExpenses(Guid userId, DateOnly from, DateOnly to);
    ExpensesResponse GetForecast(Guid userId);
}

public class AnalyticsService : IAnalyticsService
{
    private const int ForecastDays = 30;
    private const int MaxPeriodDays = 366 * 5;   // не больше ~5 лет, чтобы запрос не считался слишком долго

    private readonly ISubscriptionRepository _repository;
    private readonly TimeProvider _time;

    public AnalyticsService(ISubscriptionRepository repository, TimeProvider time)
    {
        _repository = repository;
        _time = time;
    }

    /// <summary>Сколько пользователь заплатил (или заплатит) по подпискам за период [from; to].</summary>
    public ExpensesResponse GetExpenses(Guid userId, DateOnly from, DateOnly to)
    {
        if (from > to)
            throw new AppException(400, "Дата начала периода не может быть позже даты конца");

        if (from.Year < 2000 || to.Year > 2100)
            throw new AppException(400, "Период должен быть между 2000 и 2100 годом");

        if (to.DayNumber - from.DayNumber > MaxPeriodDays)
            throw new AppException(400, "Период не может быть больше 5 лет");

        return Calculate(userId, from, to);
    }

    /// <summary>Прогноз: что спишется за ближайшие 30 дней (начиная с завтрашнего).</summary>
    public ExpensesResponse GetForecast(Guid userId)
    {
        DateOnly today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        return Calculate(userId, today.AddDays(1), today.AddDays(ForecastDays));
    }

    private ExpensesResponse Calculate(Guid userId, DateOnly from, DateOnly to)
    {
        DateOnly today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var items = new List<SubscriptionExpense>();
        decimal total = 0;

        foreach (var subscription in _repository.GetByUser(userId).OrderBy(s => s.Name))
        {
            int payments = PaymentCalendar.ChargesBetween(subscription, from, to, today).Count;
            if (payments == 0)
                continue;

            decimal amount = payments * subscription.Price;
            total += amount;
            items.Add(new SubscriptionExpense(subscription.Id, subscription.Name, payments, amount));
        }

        return new ExpensesResponse(from, to, total, items);
    }
}
