using System.Text.Json.Serialization;

namespace SubscriptionManager.Dtos;

/// <summary>Единый формат ошибки для всех эндпоинтов.</summary>
public record ErrorResponse(
    string Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    Dictionary<string, string[]>? Fields = null);
