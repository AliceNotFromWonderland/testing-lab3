namespace SubscriptionManager.Dtos;

/// <summary>Расходы по одной подписке за период.</summary>
public record SubscriptionExpense(Guid SubscriptionId, string Name, int Payments, decimal Amount);

public record ExpensesResponse(DateOnly From, DateOnly To, decimal Total, List<SubscriptionExpense> Items);
