using System.ComponentModel.DataAnnotations;
using SubscriptionManager.Models;

namespace SubscriptionManager.Dtos;

/// <summary>Один и тот же запрос используется и для создания, и для изменения подписки.</summary>
public class SubscriptionRequest
{
    [Required(ErrorMessage = "Укажите название")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Название от 1 до 100 символов")]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Укажите стоимость")]
    [Range(0.01, 1000000, ErrorMessage = "Стоимость должна быть от 0.01 до 1 000 000")]
    public decimal? Price { get; set; }

    [Required(ErrorMessage = "Укажите период (Week, Month или Year)")]
    public BillingPeriod? Period { get; set; }

    [Required(ErrorMessage = "Укажите дату начала")]
    public DateOnly? StartDate { get; set; }

    [StringLength(500, ErrorMessage = "Комментарий не длиннее 500 символов")]
    public string? Comment { get; set; }
}

public class ChangeStatusRequest
{
    [Required(ErrorMessage = "Укажите статус (Active, Paused или Cancelled)")]
    public SubscriptionStatus? Status { get; set; }
}

public record SubscriptionResponse(
    Guid Id,
    string Name,
    decimal Price,
    BillingPeriod Period,
    DateOnly StartDate,
    DateOnly? EndDate,
    SubscriptionStatus Status,
    string? Comment,
    DateOnly? NextPaymentDate);
