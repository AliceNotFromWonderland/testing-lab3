namespace SubscriptionManager.Models;

/// <summary>
/// Сущность 2 из 2: подписка пользователя (Netflix, Яндекс Плюс и т.д.).
/// Сам сервис деньги не списывает, он только хранит данные о подписке
/// и по ним считает, сколько пользователь тратит.
/// </summary>
public class Subscription
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }                 // стоимость одного списания (одна валюта на весь сервис)
    public BillingPeriod Period { get; set; }
    public DateOnly StartDate { get; set; }            // дата первого списания
    public DateOnly? EndDate { get; set; }             // заполняется при отмене
    public SubscriptionStatus Status { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}
