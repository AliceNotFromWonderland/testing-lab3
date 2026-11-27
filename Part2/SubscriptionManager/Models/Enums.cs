namespace SubscriptionManager.Models;

/// <summary>Как часто списывается плата.</summary>
public enum BillingPeriod
{
    Week,
    Month,
    Year
}

public enum SubscriptionStatus
{
    Active,     // действует, платежи идут
    Paused,     // приостановлена
    Cancelled   // отменена, назад не возвращается
}
