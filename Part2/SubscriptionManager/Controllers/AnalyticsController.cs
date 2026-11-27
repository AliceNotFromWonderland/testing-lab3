using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SubscriptionManager.Infrastructure;
using SubscriptionManager.Services;

namespace SubscriptionManager.Controllers;

[ApiController]
[Authorize]
[Route("api/analytics")]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _service;

    public AnalyticsController(IAnalyticsService service)
    {
        _service = service;
    }

    /// <summary>Расходы за период: GET /api/analytics/expenses?from=2026-01-01&amp;to=2026-12-31</summary>
    [HttpGet("expenses")]
    public IActionResult GetExpenses([FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
    {
        if (from == null || to == null)
            throw new AppException(400, "Укажите параметры from и to в формате ГГГГ-ММ-ДД");

        return Ok(_service.GetExpenses(User.GetUserId(), from.Value, to.Value));
    }

    /// <summary>Прогноз расходов на ближайшие 30 дней.</summary>
    [HttpGet("forecast")]
    public IActionResult GetForecast()
    {
        return Ok(_service.GetForecast(User.GetUserId()));
    }
}
