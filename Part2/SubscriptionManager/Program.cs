using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using SubscriptionManager.Dtos;
using SubscriptionManager.Infrastructure;
using SubscriptionManager.Repositories;
using SubscriptionManager.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Контроллеры и формат JSON ----------
builder.Services
    .AddControllers(options =>
    {
        // Сообщение для неверного значения в адресной строке (например ?status=Foo)
        options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor(
            (value, field) => $"Значение '{value}' недопустимо для поля {field}");
        options.ModelBindingMessageProvider.SetNonPropertyAttemptedValueIsInvalidAccessor(
            value => $"Значение '{value}' недопустимо");
    })
    .AddJsonOptions(options =>
    {
        // Period и Status в JSON пишем словами (Month, Active), а не числами
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// Ошибки проверки входных данных ([Required], [Range] и т.д.) возвращаем в нашем едином формате
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var fields = new Dictionary<string, string[]>();

        foreach (var entry in context.ModelState)
        {
            if (entry.Value == null || entry.Value.Errors.Count == 0)
                continue;

            // Служебная ошибка "request is required" появляется вместе с настоящей - она только мешает
            if (entry.Key == "request" || entry.Key == "")
                continue;

            if (entry.Key == "$")
            {
                fields["body"] = new[] { "Тело запроса не является корректным JSON" };
            }
            else if (entry.Key.StartsWith("$."))
            {
                // Ошибка разбора JSON (неверный период, статус или дата). Системный текст английский,
                // поэтому пишем свой, а в имени поля убираем "$."
                string name = entry.Key.Substring(2);
                fields[name] = new[] { $"Поле {name} имеет неверный формат или значение" };
            }
            else
            {
                fields[entry.Key] = entry.Value.Errors
                    .Select(err => string.IsNullOrEmpty(err.ErrorMessage) ? "Некорректное значение" : err.ErrorMessage)
                    .ToArray();
            }
        }

        if (fields.Count == 0)
            return new BadRequestObjectResult(new ErrorResponse("Тело запроса пустое или имеет неверный формат"));

        return new BadRequestObjectResult(new ErrorResponse("Некорректные данные запроса", fields));
    };
});

// ---------- Слои приложения ----------
// Репозитории и AuthService - в одном экземпляре, потому что хранят данные в памяти
builder.Services.AddSingleton<IUserRepository, InMemoryUserRepository>();
builder.Services.AddSingleton<ISubscriptionRepository, InMemorySubscriptionRepository>();
builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
builder.Services.AddSingleton<IAuthService, AuthService>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();

// ---------- Авторизация по токену ----------
builder.Services
    .AddAuthentication(TokenAuthenticationHandler.SchemeName)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TokenAuthenticationHandler>(
        TokenAuthenticationHandler.SchemeName, null);
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));   // проверка, что сервис работает

app.Run();
