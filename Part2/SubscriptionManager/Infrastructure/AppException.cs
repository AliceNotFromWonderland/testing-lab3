namespace SubscriptionManager.Infrastructure;

/// <summary>
/// Ошибка бизнес-логики, которую надо показать пользователю (400, 401, 404, 409...).
/// Её ловит ErrorHandlingMiddleware и превращает в JSON-ответ.
/// </summary>
public class AppException : Exception
{
    public int StatusCode { get; }

    public AppException(int statusCode, string message) : base(message)
    {
        StatusCode = statusCode;
    }
}
