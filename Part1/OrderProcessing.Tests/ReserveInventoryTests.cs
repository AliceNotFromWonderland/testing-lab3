using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Shop.Orders.Tests;

// ===========================================================================
// Юнит-тесты блока 5 "Reserve inventory" метода OrderProcessingService.PlaceOrderAsync.
//
// Блок 5 - это цикл по строкам заказа:
//   - для каждой строки вызываем IInventoryService.TryReserveAsync;
//   - если склад ответил false - возвращаем уже зарезервированные строки (ReleaseAsync)
//     и завершаем заказ с ошибкой OutOfStock;
//   - если TryReserveAsync выбросил исключение - то же самое возвращение резервов и повторный throw
//     (в исходном коде этого не было, это найденный тестами дефект, исправлен в сервисе - см. отчёт).
//
// Используются ручные заглушки (fake) вместо Moq: так проще проверять порядок и число вызовов склада.
// Все зависимости, кроме склада - простые заглушки "всё хорошо", чтобы тест проверял только блок 5.
// ===========================================================================

#region Заглушки

internal sealed class FakeInventory : IInventoryService
{
    public readonly HashSet<string> OutOfStock = new();
    public readonly HashSet<string> ThrowOnReserve = new();
    public readonly HashSet<string> ThrowOnRelease = new();

    public readonly List<(string Sku, int Qty, CancellationToken Ct)> ReserveCalls = new();
    public readonly List<(string Sku, int Qty, CancellationToken Ct)> ReleaseCalls = new();

    /// <summary>Вызывается после успешного резерва строки (нужно, чтобы отменить токен "посреди" цикла).</summary>
    public Action<string>? AfterReserve;

    public Task<bool> TryReserveAsync(string sku, int qty, CancellationToken ct)
    {
        ReserveCalls.Add((sku, qty, ct));
        ct.ThrowIfCancellationRequested(); // настоящий склад тоже реагирует на отмену
        if (ThrowOnReserve.Contains(sku)) throw new InvalidOperationException("inventory down");
        if (OutOfStock.Contains(sku)) return Task.FromResult(false);
        AfterReserve?.Invoke(sku);
        return Task.FromResult(true);
    }

    public Task ReleaseAsync(string sku, int qty, CancellationToken ct)
    {
        ReleaseCalls.Add((sku, qty, ct));
        if (ThrowOnRelease.Contains(sku)) throw new TimeoutException("release timeout");
        return Task.CompletedTask;
    }

    public IEnumerable<string> ReservedSkus => ReserveCalls.Select(c => c.Sku);
    public IEnumerable<(string Sku, int Qty)> Released => ReleaseCalls.Select(c => (c.Sku, c.Qty));
}

internal sealed class FakeOrders : IOrderRepository
{
    public Order? Existing;
    public Exception? SaveException;
    public readonly List<Order> Saved = new();

    public Task<Order?> GetByIdempotencyKeyAsync(string key, CancellationToken ct) => Task.FromResult(Existing);
    public Task SaveAsync(Order order, CancellationToken ct)
    {
        if (SaveException is not null) throw SaveException;
        Saved.Add(order);
        return Task.CompletedTask;
    }
}

internal sealed class FakePayments : IPaymentGateway
{
    public int ChargeCalls;
    public Exception? ChargeException;                 // если задано - ChargeAsync бросает его
    public readonly Queue<PaymentResult> Scripted = new();   // заранее заданные ответы (по очереди)

    public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken ct)
    {
        ChargeCalls++;
        if (ChargeException is not null) throw ChargeException;
        var result = Scripted.Count > 0 ? Scripted.Dequeue() : new PaymentResult(true, false, "tx-1", null);
        return Task.FromResult(result);
    }
    public Task RefundAsync(string transactionId, CancellationToken ct) => Task.CompletedTask;
}

internal sealed class FakeDiscounts : IDiscountEngine
{
    public Exception? Exception;

    public Task<IReadOnlyList<Discount>> GetApplicableAsync(
        Customer customer, IReadOnlyList<OrderLine> lines, DateTimeOffset now, CancellationToken ct)
    {
        if (Exception is not null) throw Exception;
        return Task.FromResult<IReadOnlyList<Discount>>(Array.Empty<Discount>());
    }
}

internal sealed class FakeTax : ITaxCalculator
{
    public decimal Calculate(string countryCode, decimal taxableAmount) => 0m; // налог 0, чтобы total == subtotal
}

internal sealed class FakeNotifications : INotificationService
{
    public Task SendConfirmationAsync(Order order, string email, CancellationToken ct) => Task.CompletedTask;
}

internal sealed class FakeUow : IUnitOfWork
{
    public Task<T> ExecuteAsync<T>(Func<Task<T>> work, CancellationToken ct) => work();
}

internal sealed class FakeClock : IClock
{
    // среда 2026-10-14 12:00 UTC - не выходной, "счастливых часов" нет
    public DateTimeOffset UtcNow => new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);
}

internal sealed class FakeDelayer : IDelayer
{
    public Exception? Exception;

    public Task DelayAsync(TimeSpan delay, CancellationToken ct)
    {
        if (Exception is not null) throw Exception;
        return Task.CompletedTask;
    }
}

/// <summary>Логгер, который просто запоминает записи, чтобы можно было проверить уровень сообщения.</summary>
internal sealed class ListLogger<T> : ILogger<T>
{
    public readonly List<(LogLevel Level, string Message)> Entries = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter)
        => Entries.Add((logLevel, formatter(state, exception)));

    public int Count(LogLevel level) => Entries.Count(e => e.Level == level);
}

#endregion

[TestFixture]
public class ReserveInventoryTests
{
    private FakeInventory _inventory = null!;
    private FakeOrders _orders = null!;
    private FakePayments _payments = null!;
    private ListLogger<OrderProcessingService> _logger = null!;
    private OrderOptions _options = null!;

    [SetUp]
    public void SetUp()
    {
        _inventory = new FakeInventory();
        _orders = new FakeOrders();
        _payments = new FakePayments();
        _logger = new ListLogger<OrderProcessingService>();
        _options = new OrderOptions();
    }

    // ------------------------------------------------------------------
    // Вспомогательные методы
    // ------------------------------------------------------------------

    private OrderProcessingService CreateSut() => new(
        _orders, _inventory, _payments, new FakeDiscounts(), new FakeTax(),
        new FakeNotifications(), new FakeUow(), new FakeClock(), new FakeDelayer(),
        _options, _logger);

    /// <summary>Заказ из строк (sku, количество); цена каждой позиции 10, налога и скидок нет.</summary>
    private static PlaceOrderRequest Request(params (string Sku, int Qty)[] lines) => new(
        "key-1",
        new Customer(Guid.NewGuid(), "jane@example.com", CustomerTier.Standard, "FI"),
        lines.Select(l => new OrderLine(l.Sku, l.Qty, 10m)).ToList(),
        "tok");

    private static void AssertOutOfStock(OrderResult result)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Failure, Is.EqualTo(FailureReason.OutOfStock));
            Assert.That(result.Order, Is.Null);
        });
    }

    // ------------------------------------------------------------------
    // 1. Успешный резерв
    // ------------------------------------------------------------------

    [Test]
    public async Task Reserve_SingleLine_ReservesRequestedSkuAndQuantity()
    {
        await CreateSut().PlaceOrderAsync(Request(("A", 3)));

        Assert.That(_inventory.ReserveCalls.Select(c => (c.Sku, c.Qty)), Is.EqualTo(new[] { ("A", 3) }));
    }

    [Test]
    public async Task Reserve_SeveralLines_ReservesEachLineOnceInOrderOfTheOrder()
    {
        await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 2), ("C", 3)));

        Assert.That(_inventory.ReserveCalls.Select(c => (c.Sku, c.Qty)),
            Is.EqualTo(new[] { ("A", 1), ("B", 2), ("C", 3) }));
    }

    [Test]
    public async Task Reserve_AllLinesAvailable_ReleasesNothingAndMovesOnToPayment()
    {
        var result = await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1)));

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Order!.Status, Is.EqualTo(OrderStatus.Confirmed));
            Assert.That(_inventory.ReleaseCalls, Is.Empty);
            Assert.That(_payments.ChargeCalls, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Reserve_SameSkuInTwoLines_EachLineIsReservedSeparately()
    {
        // Код не объединяет одинаковые SKU: это зафиксированное текущее поведение
        await CreateSut().PlaceOrderAsync(Request(("A", 1), ("A", 2)));

        Assert.That(_inventory.ReserveCalls.Select(c => (c.Sku, c.Qty)), Is.EqualTo(new[] { ("A", 1), ("A", 2) }));
    }

    [Test]
    public async Task Reserve_MaximumNumberOfLines_AllLinesAreReserved()
    {
        var lines = Enumerable.Range(1, 50).Select(i => ($"SKU-{i}", 1)).ToArray();

        var result = await CreateSut().PlaceOrderAsync(Request(lines));

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_inventory.ReserveCalls.Count, Is.EqualTo(50));
    }

    [Test]
    public async Task Reserve_ForwardsCallersCancellationToken()
    {
        using var cts = new CancellationTokenSource();

        await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1)), cts.Token);

        Assert.That(_inventory.ReserveCalls.All(c => c.Ct == cts.Token), Is.True);
    }

    // ------------------------------------------------------------------
    // 2. Товара нет на складе
    // ------------------------------------------------------------------

    [Test]
    public async Task Reserve_FirstLineOutOfStock_FailsAndHasNothingToRelease()
    {
        _inventory.OutOfStock.Add("A");

        var result = await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1)));

        AssertOutOfStock(result);
        Assert.That(_inventory.ReleaseCalls, Is.Empty);
        Assert.That(_inventory.ReservedSkus, Is.EqualTo(new[] { "A" }), "после отказа остальные строки не резервируются");
    }

    [Test]
    public async Task Reserve_MiddleLineOutOfStock_ReleasesExactlyTheLinesReservedBefore()
    {
        _inventory.OutOfStock.Add("C");
        var request = Request(("A", 1), ("B", 2), ("C", 3), ("D", 4));

        var result = await CreateSut().PlaceOrderAsync(request);

        AssertOutOfStock(result);
        Assert.That(_inventory.Released, Is.EquivalentTo(new[] { ("A", 1), ("B", 2) }));
    }

    [Test]
    public async Task Reserve_MiddleLineOutOfStock_DoesNotTryLinesAfterIt()
    {
        _inventory.OutOfStock.Add("C");

        await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1), ("C", 1), ("D", 1)));

        Assert.That(_inventory.ReservedSkus, Is.EqualTo(new[] { "A", "B", "C" }));
    }

    [Test]
    public async Task Reserve_LastLineOutOfStock_ReleasesAllPreviousLines()
    {
        _inventory.OutOfStock.Add("C");

        var result = await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 2), ("C", 3)));

        AssertOutOfStock(result);
        Assert.That(_inventory.Released, Is.EquivalentTo(new[] { ("A", 1), ("B", 2) }));
    }

    [Test]
    public async Task Reserve_OutOfStock_MessageNamesTheSkuThatFailed()
    {
        _inventory.OutOfStock.Add("B");

        var result = await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1)));

        Assert.That(result.Message, Is.EqualTo("SKU B is out of stock."));
    }

    [Test]
    public async Task Reserve_OutOfStock_OrderIsNotChargedNotSavedAndFailedSkuIsNotReleased()
    {
        _inventory.OutOfStock.Add("B");

        await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1)));

        Assert.Multiple(() =>
        {
            Assert.That(_payments.ChargeCalls, Is.EqualTo(0));
            Assert.That(_orders.Saved, Is.Empty);
            Assert.That(_inventory.Released.Select(r => r.Sku), Does.Not.Contain("B"));
        });
    }

    [Test]
    public async Task Reserve_OutOfStock_RollbackIgnoresCallersCancellationToken()
    {
        // откат должен дойти до конца, даже если вызывающий уже отменил запрос -> CancellationToken.None
        using var cts = new CancellationTokenSource();
        _inventory.OutOfStock.Add("B");

        await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1)), cts.Token);

        Assert.That(_inventory.ReleaseCalls.Count, Is.EqualTo(1));
        Assert.That(_inventory.ReleaseCalls[0].Ct, Is.EqualTo(CancellationToken.None));
    }

    // ------------------------------------------------------------------
    // 3. Сбой при откате (ReleaseAsync бросает исключение)
    // ------------------------------------------------------------------

    [Test]
    public async Task Reserve_ReleaseThrowsForOneLine_OtherLinesAreStillReleased()
    {
        _inventory.OutOfStock.Add("C");
        _inventory.ThrowOnRelease.Add("A");

        var result = await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1), ("C", 1)));

        AssertOutOfStock(result); // сбой отката не заменяет исходную причину отказа
        Assert.That(_inventory.Released.Select(r => r.Sku), Is.EquivalentTo(new[] { "A", "B" }));
        Assert.That(_logger.Count(LogLevel.Error), Is.EqualTo(1));
    }

    [Test]
    public async Task Reserve_ReleaseThrowsForEveryLine_ExceptionsAreSwallowedAndLogged()
    {
        _inventory.OutOfStock.Add("C");
        _inventory.ThrowOnRelease.Add("A");
        _inventory.ThrowOnRelease.Add("B");

        var result = await CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1), ("C", 1)));

        AssertOutOfStock(result);
        Assert.That(_logger.Count(LogLevel.Error), Is.EqualTo(2));
    }

    // ------------------------------------------------------------------
    // 4. Склад бросает исключение при резерве (TryReserveAsync).
    //    В исходной версии метода эти тесты падали: резерв не возвращался.
    // ------------------------------------------------------------------

    [Test]
    public void Reserve_InventoryThrowsOnSecondLine_FirstLineIsReleasedAndExceptionPropagates()
    {
        _inventory.ThrowOnReserve.Add("B");

        var ex = Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1), ("C", 1))));

        Assert.That(ex!.Message, Is.EqualTo("inventory down"));
        Assert.That(_inventory.Released, Is.EqualTo(new[] { ("A", 1) }));
        Assert.That(_inventory.ReservedSkus, Is.EqualTo(new[] { "A", "B" }), "строка C уже не обрабатывается");
        Assert.That(_payments.ChargeCalls, Is.EqualTo(0));
        Assert.That(_orders.Saved, Is.Empty);
    }

    [Test]
    public void Reserve_InventoryThrowsOnFirstLine_NothingToReleaseAndExceptionPropagates()
    {
        _inventory.ThrowOnReserve.Add("A");

        Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1))));

        Assert.That(_inventory.ReleaseCalls, Is.Empty);
        Assert.That(_payments.ChargeCalls, Is.EqualTo(0));
    }

    [Test]
    public void Reserve_InventoryThrowsAndReleaseAlsoThrows_OriginalExceptionIsReported()
    {
        _inventory.ThrowOnReserve.Add("B");
        _inventory.ThrowOnRelease.Add("A");

        var ex = Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1))));

        Assert.That(ex!.Message, Is.EqualTo("inventory down")); // а не "release timeout"
    }

    [Test]
    public void Reserve_CallerCancelsBetweenLines_ReservedLinesAreReleasedAndCancellationPropagates()
    {
        using var cts = new CancellationTokenSource();
        _inventory.AfterReserve = sku => { if (sku == "A") cts.Cancel(); };

        Assert.Throws<OperationCanceledException>(() =>
            CreateSut().PlaceOrderAsync(Request(("A", 1), ("B", 1)), cts.Token).GetAwaiter().GetResult());

        Assert.That(_inventory.Released, Is.EqualTo(new[] { ("A", 1) }));
        Assert.That(_inventory.ReleaseCalls[0].Ct, Is.EqualTo(CancellationToken.None));
    }

    // ------------------------------------------------------------------
    // 5. Случаи, когда блок 5 вообще не должен выполняться
    // ------------------------------------------------------------------

    [Test]
    public async Task Reserve_OrderGoesToManualReview_InventoryIsNotTouched()
    {
        // total = 10 000 >= ManualReviewThreshold (по умолчанию 10 000)
        var request = new PlaceOrderRequest("key-1",
            new Customer(Guid.NewGuid(), "jane@example.com", CustomerTier.Standard, "FI"),
            new[] { new OrderLine("BIG", 1, 10_000m) }, "tok");

        var result = await CreateSut().PlaceOrderAsync(request);

        Assert.That(result.Order!.Status, Is.EqualTo(OrderStatus.PendingReview));
        Assert.That(_inventory.ReserveCalls, Is.Empty);
    }

    [Test]
    public async Task Reserve_InvalidRequest_InventoryIsNotTouched()
    {
        var result = await CreateSut().PlaceOrderAsync(Request(("A", 0)));

        Assert.That(result.Failure, Is.EqualTo(FailureReason.Validation));
        Assert.That(_inventory.ReserveCalls, Is.Empty);
    }

    [Test]
    public async Task Reserve_DuplicateRequest_InventoryIsNotTouched()
    {
        _orders.Existing = new Order { IdempotencyKey = "key-1", Status = OrderStatus.Confirmed };

        var result = await CreateSut().PlaceOrderAsync(Request(("A", 1)));

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_inventory.ReserveCalls, Is.Empty);
    }
}
