using SubscriptionManager.Dtos;

namespace SubscriptionManager.Infrastructure;

/// <summary>Ловит все исключения, чтобы сервис не падал и всегда отвечал в одном формате.</summary>
public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException ex)
        {
            context.Response.StatusCode = ex.StatusCode;
            await context.Response.WriteAsJsonAsync(new ErrorResponse(ex.Message));
        }
        catch (Exception ex)
        {
            // подробности только в лог, пользователю - общее сообщение
            _logger.LogError(ex, "Необработанная ошибка при {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new ErrorResponse("Внутренняя ошибка сервера"));
        }
    }
}
