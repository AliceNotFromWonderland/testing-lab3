using SubscriptionManager.Models;

namespace SubscriptionManager.Services;

/// <summary>
/// Расчёт дат списаний. Класс ничего не хранит, только считает по данным подписки.
///
/// Списания происходят в StartDate, StartDate + 1 период, StartDate + 2 периода и т.д.
/// Каждая дата считается от StartDate (а не от предыдущей), поэтому подписка от 31 января
/// списывается 31.01, 28.02 (в високосный год 29.02), 31.03, 30.04 и так далее без "сползания" на 28 число.
/// </summary>
public static class PaymentCalendar
{
    /// <summary>Дата n-го списания (n = 0 - первое).</summary>
    public static DateOnly ChargeDate(Subscription s, int n)
    {
        return s.Period switch
        {
            BillingPeriod.Week => s.StartDate.AddDays(7 * n),
            BillingPeriod.Month => s.StartDate.AddMonths(n),
            BillingPeriod.Year => s.StartDate.AddYears(n),
            _ => throw new ArgumentOutOfRangeException(nameof(s))
        };
    }

    /// <summary>
    /// Последний день, до которого подписка ещё списывает деньги.
    /// Отменённая - до даты отмены; приостановленная - до сегодняшнего дня
    /// (историю пауз мы не храним, поэтому считаем, что она встала на паузу сегодня).
    /// </summary>
    private static DateOnly LastChargeDay(Subscription s, DateOnly today)
    {
        DateOnly last = DateOnly.MaxValue;

        if (s.EndDate != null)
            last = s.EndDate.Value;

        if (s.Status == SubscriptionStatus.Paused && today < last)
            last = today;

        return last;
    }

    /// <summary>Все даты списаний в промежутке [from; to] включительно.</summary>
    public static List<DateOnly> ChargesBetween(Subscription s, DateOnly from, DateOnly to, DateOnly today)
    {
        var result = new List<DateOnly>();
        DateOnly last = LastChargeDay(s, today);

        for (int n = 0; ; n++)
        {
            DateOnly date = ChargeDate(s, n);

            if (date > to || date > last)
                break;

            if (date >= from)
                result.Add(date);
        }

        return result;
    }

    /// <summary>Ближайшее списание строго после сегодняшнего дня. Null, если больше списаний не будет.</summary>
    public static DateOnly? NextChargeDate(Subscription s, DateOnly today)
    {
        if (s.Status != SubscriptionStatus.Active)
            return null;

        for (int n = 0; ; n++)
        {
            DateOnly date = ChargeDate(s, n);

            if (s.EndDate != null && date > s.EndDate.Value)
                return null;

            if (date > today)
                return date;
        }
    }
}
