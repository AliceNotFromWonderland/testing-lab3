using NUnit.Framework;

namespace Shop.Orders.Tests;

// ===========================================================================
// Тесты на пробелы в OrderProcessingServiceTests (дополнение к заданию 3): высокий процент покрытия
// строк не гарантирует, что проверено поведение, поэтому здесь тесты на то,
// чего в исходных тестах нет. Заглушки берутся из ReserveInventoryTests.cs.
// ===========================================================================

[TestFixture]
public class OrderProcessingGapTests
{
    private FakeInventory _inventory = null!;
    private FakeOrders _orders = null!;
    private FakePayments _payments = null!;
    private FakeDiscounts _discounts = null!;
    private FakeDelayer _delayer = null!;

    [SetUp]
    public void SetUp()
    {
        _inventory = new FakeInventory();
        _orders = new FakeOrders();
        _payments = new FakePayments();
        _discounts = new FakeDiscounts();
        _delayer = new FakeDelayer();
    }

    private OrderProcessingService CreateSut() => new(
        _orders, _inventory, _payments, _discounts, new FakeTax(),
        new FakeNotifications(), new FakeUow(), new FakeClock(), _delayer,
        new OrderOptions(), new ListLogger<OrderProcessingService>());

    private static PlaceOrderRequest Request(decimal unitPrice = 10m) => new(
        "key-1",
        new Customer(Guid.NewGuid(), "jane@example.com", CustomerTier.Standard, "FI"),
        new[] { new OrderLine("A", 1, unitPrice), new OrderLine("B", 2, unitPrice) },
        "tok");

    [Test]
    public void ManualReview_SaveFails_ExceptionPropagatesAndNothingElseHappens()
    {
        _orders.SaveException = new InvalidOperationException("db down");

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => CreateSut().PlaceOrderAsync(Request(10_000m)));

        Assert.That(ex!.Message, Is.EqualTo("db down"));
        Assert.That(_inventory.ReserveCalls, Is.Empty);
        Assert.That(_payments.ChargeCalls, Is.EqualTo(0));
    }

    [Test]
    public void DiscountEngineThrows_ExceptionPropagatesBeforeAnyInventoryOrPaymentWork()
    {
        _discounts.Exception = new InvalidOperationException("discounts down");

        Assert.ThrowsAsync<InvalidOperationException>(() => CreateSut().PlaceOrderAsync(Request()));

        Assert.That(_inventory.ReserveCalls, Is.Empty);
        Assert.That(_payments.ChargeCalls, Is.EqualTo(0));
    }

    // Тесты ниже описывают дефекты BUG-A, BUG-B, BUG-C (см. отчёт); на исходном коде они падали, дефекты исправлены в сервисе.
    [Test]
    public void ChargeThrows_ReservedInventoryIsReleased()
    {
        _payments.ChargeException = new InvalidOperationException("gateway crashed");

        Assert.ThrowsAsync<InvalidOperationException>(() => CreateSut().PlaceOrderAsync(Request()));

        Assert.That(_inventory.ReleaseCalls.Count, Is.EqualTo(2), "обе строки должны быть возвращены на склад");
    }

    [Test]
    public void CancelledDuringRetryDelay_ReservedInventoryIsReleased()
    {
        _payments.Scripted.Enqueue(new PaymentResult(false, true, null, "timeout")); // временный сбой -> пауза
        _delayer.Exception = new OperationCanceledException();

        Assert.Throws<OperationCanceledException>(() => CreateSut().PlaceOrderAsync(Request()).GetAwaiter().GetResult());

        Assert.That(_inventory.ReleaseCalls.Count, Is.EqualTo(2));
    }

    [Test]
    public async Task NullCustomer_ReturnsValidationFailure()
    {
        var request = new PlaceOrderRequest("key-1", null!, new[] { new OrderLine("A", 1, 10m) }, "tok");

        var result = await CreateSut().PlaceOrderAsync(request);

        Assert.That(result.Failure, Is.EqualTo(FailureReason.Validation));
    }
}
