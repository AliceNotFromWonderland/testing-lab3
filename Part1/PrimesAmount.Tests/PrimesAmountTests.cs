using System.Collections.Concurrent;
using NUnit.Framework;

namespace async_tests.Tests;

// ---------------------------------------------------------------------------
// Тестовый двойник вместо настоящего PrimeService. Метод CountPrimesAmount
// вызывает сервис из нескольких потоков (Parallel.For), поэтому вызовы пишутся
// в потокобезопасную очередь: в обычный List<T> часть записей могла бы потеряться.
// ---------------------------------------------------------------------------

/// <summary>Подставка вместо PrimeService: простота числа задаётся лямбдой, все вызовы записываются.</summary>
internal sealed class FakePrimeService : PrimeService
{
    private readonly Func<int, bool> _isPrime;
    private readonly ConcurrentQueue<int> _calls = new();
    private int _clearCacheCalls;

    public FakePrimeService(Func<int, bool> isPrime) => _isPrime = isPrime;

    /// <summary>С какими аргументами вызывали CheckIsPrime (порядок не определён - вызовы параллельные).</summary>
    public int[] Calls => _calls.ToArray();

    public int ClearCacheCalls => Volatile.Read(ref _clearCacheCalls);

    public override bool CheckIsPrime(int p)
    {
        _calls.Enqueue(p);
        return _isPrime(p);
    }

    public override void ClearCache() => Interlocked.Increment(ref _clearCacheCalls);
}

[TestFixture]
public class PrimesAmountTests
{
    // Эталон: простая и заведомо правильная проверка, написанная независимо от тестируемого кода
    private static bool NaiveIsPrime(int n)
    {
        if (n < 2) return false;
        for (int d = 2; d * d <= n; d++)
            if (n % d == 0) return false;
        return true;
    }

    // Числа, которые должны оказаться в результате для границы border (верхняя граница НЕ включается,
    // так как в коде Parallel.For(2, border))
    private static int[] ExpectedPrimes(int border) =>
        Enumerable.Range(2, Math.Max(0, border - 2)).Where(NaiveIsPrime).ToArray();

    private static FakePrimeService RealisticService() => new(NaiveIsPrime);

    // ------------------------------------------------------------------
    // Конструктор и свойства
    // ------------------------------------------------------------------

    [Test]
    public void Constructor_PositiveBorder_StoresBorder()
    {
        var sut = new PrimesAmount(10);

        Assert.That(sut.Border, Is.EqualTo(10));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(int.MinValue)]
    public void Constructor_NotNaturalBorder_ThrowsArgumentException(int border)
    {
        Assert.Throws<ArgumentException>(() => new PrimesAmount(border));
    }

    [Test]
    public void Count_BeforeAnyCalculation_Throws()
    {
        var sut = new PrimesAmount(10);

        Assert.Throws<Exception>(() => { var _ = sut.Count; });
    }

    // ------------------------------------------------------------------
    // Граничные значения border
    // ------------------------------------------------------------------

    [Test]
    public void CountPrimesAmount_BorderIsOne_ReturnsEmptyAndDoesNotTouchService()
    {
        var service = RealisticService();

        var result = new PrimesAmount(1).CountPrimesAmount(service);

        Assert.That(result, Is.Empty);
        Assert.That(service.Calls, Is.Empty);
        // при border = 1 блок if пропускается целиком, поэтому и ClearCache не вызывается
        Assert.That(service.ClearCacheCalls, Is.EqualTo(0));
    }

    [Test]
    public void CountPrimesAmount_BorderIsTwo_ReturnsEmpty_BecauseUpperBoundIsExclusive()
    {
        var service = RealisticService();

        var result = new PrimesAmount(2).CountPrimesAmount(service);

        Assert.That(result, Is.Empty);
        Assert.That(service.Calls, Is.Empty);
        Assert.That(service.ClearCacheCalls, Is.EqualTo(1));
    }

    [Test]
    public void CountPrimesAmount_BorderIsThree_ChecksOnlyNumberTwo()
    {
        var service = RealisticService();

        var result = new PrimesAmount(3).CountPrimesAmount(service);

        Assert.That(service.Calls, Is.EqualTo(new[] { 2 }));
        Assert.That(result, Is.EquivalentTo(new[] { 2 }));
    }

    // ------------------------------------------------------------------
    // Основной сценарий. Вызовы идут параллельно, поэтому порядок элементов в очереди
    // не определён: сравниваем как множества (EquivalentTo), а не по позициям.
    // ------------------------------------------------------------------

    [Test]
    public void CountPrimesAmount_SmallBorder_ReturnsAllPrimesBelowBorder()
    {
        var result = new PrimesAmount(20).CountPrimesAmount(RealisticService());

        Assert.That(result, Is.EquivalentTo(new[] { 2, 3, 5, 7, 11, 13, 17, 19 }));
    }

    [Test]
    public void CountPrimesAmount_BorderItselfIsPrime_BorderIsNotIncluded()
    {
        // 11 - простое, но Parallel.For(2, 11) до него не доходит.
        // Тест фиксирует ТЕКУЩЕЕ поведение; если по заданию граница должна включаться - это баг.
        var result = new PrimesAmount(11).CountPrimesAmount(RealisticService());

        Assert.That(result, Is.EquivalentTo(new[] { 2, 3, 5, 7 }));
        Assert.That(result, Is.Not.Contains(11));
    }

    [Test]
    public void CountPrimesAmount_EveryNumberFromTwoToBorderMinusOneIsCheckedExactlyOnce()
    {
        var service = RealisticService();

        new PrimesAmount(500).CountPrimesAmount(service);

        // сортируем, т.к. порядок вызовов недетерминирован
        Assert.That(service.Calls.OrderBy(x => x), Is.EqualTo(Enumerable.Range(2, 498)));
    }

    [Test]
    public void CountPrimesAmount_ResultContainsNoDuplicates()
    {
        var result = new PrimesAmount(2000).CountPrimesAmount(RealisticService()).ToArray();

        Assert.That(result.Distinct().Count(), Is.EqualTo(result.Length));
    }

    [Test]
    public void CountPrimesAmount_ServiceSaysNothingIsPrime_ReturnsEmpty()
    {
        var service = new FakePrimeService(_ => false);

        var result = new PrimesAmount(100).CountPrimesAmount(service);

        Assert.That(result, Is.Empty);
        Assert.That(service.Calls.Length, Is.EqualTo(98));
    }

    [Test]
    public void CountPrimesAmount_ServiceSaysEverythingIsPrime_ReturnsAllNumbers()
    {
        var result = new PrimesAmount(100).CountPrimesAmount(new FakePrimeService(_ => true));

        Assert.That(result.OrderBy(x => x), Is.EqualTo(Enumerable.Range(2, 98)));
    }

    // ------------------------------------------------------------------
    // Потокобезопасность: на большом диапазоне гонка (например, обычный List вместо
    // ConcurrentQueue) обязательно проявилась бы потерей или дублем чисел.
    // Прогоняем несколько раз, т.к. одна удачная прогонка гонку не исключает.
    // ------------------------------------------------------------------

    [Test]
    public void CountPrimesAmount_LargeBorder_ResultIsStableAndCorrectOnRepeatedRuns()
    {
        const int border = 30000;
        var expected = ExpectedPrimes(border);

        for (int run = 0; run < 10; run++)
        {
            var result = new PrimesAmount(border).CountPrimesAmount(RealisticService());

            Assert.That(result.Count, Is.EqualTo(expected.Length), "прогон " + run);
            Assert.That(result.OrderBy(x => x), Is.EqualTo(expected), "прогон " + run);
        }
    }

    [Test]
    public void CountPrimesAmount_CalledTwiceOnSameInstance_ReturnsIndependentResults()
    {
        var sut = new PrimesAmount(30);

        var first = sut.CountPrimesAmount(RealisticService());
        var second = sut.CountPrimesAmount(RealisticService());

        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(second.Count, Is.EqualTo(first.Count)); // результаты не накапливаются
    }

    // ------------------------------------------------------------------
    // ClearCache
    // ------------------------------------------------------------------

    [Test]
    public void CountPrimesAmount_OnSuccess_ClearsServiceCacheExactlyOnce()
    {
        var service = RealisticService();

        new PrimesAmount(100).CountPrimesAmount(service);

        Assert.That(service.ClearCacheCalls, Is.EqualTo(1));
    }

    // ------------------------------------------------------------------
    // Ошибки внутри параллельного цикла. Parallel.For заворачивает исключения
    // в AggregateException и сначала дожидается уже запущенных итераций.
    // ------------------------------------------------------------------

    [Test]
    public void CountPrimesAmount_ServiceThrows_ReturnsEmptyQueueInsteadOfPartialResult()
    {
        // числа до 50 успешно попадают в очередь, на 50 сервис падает -> очередь должна быть очищена
        var service = new FakePrimeService(p =>
        {
            if (p == 50) throw new InvalidOperationException("boom");
            return NaiveIsPrime(p);
        });

        var result = new PrimesAmount(100).CountPrimesAmount(service);

        Assert.That(result, Is.Empty);
    }

    [Test]
    public void CountPrimesAmount_ServiceThrows_StillClearsCacheAndDoesNotRethrow()
    {
        var service = new FakePrimeService(_ => throw new InvalidOperationException("boom"));

        Assert.DoesNotThrow(() => new PrimesAmount(100).CountPrimesAmount(service));
        Assert.That(service.ClearCacheCalls, Is.EqualTo(1));
    }

    [Test]
    public void CountPrimesAmount_ServiceThrowsOnEveryCall_StillReturnsEmpty()
    {
        var result = new PrimesAmount(1000).CountPrimesAmount(
            new FakePrimeService(_ => throw new Exception("boom")));

        Assert.That(result, Is.Empty);
    }

    [Test]
    public void CountPrimesAmount_NullService_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new PrimesAmount(10).CountPrimesAmount(null!));
    }

    // ------------------------------------------------------------------
    // Свойство Count
    // ------------------------------------------------------------------

    [Test]
    public void Count_AfterCalculation_EqualsNumberOfFoundPrimes()
    {
        var sut = new PrimesAmount(100);

        var result = sut.CountPrimesAmount(RealisticService());

        Assert.That(sut.Count, Is.EqualTo(25)); // простых меньше 100 ровно 25
        Assert.That(sut.Count, Is.EqualTo(result.Count));
    }

    [Test]
    public void Count_AfterCalculationWithNoPrimes_IsZeroAndDoesNotThrow()
    {
        var sut = new PrimesAmount(2);

        sut.CountPrimesAmount(RealisticService());

        Assert.That(sut.Count, Is.EqualTo(0));
    }
}

/// <summary>
/// Проверка зависимости ConcretePrimeService. Нужна, потому что в тестах выше она заменена подставкой,
/// и ошибки реальной реализации там не видны.
/// </summary>
[TestFixture]
public class ConcretePrimeServiceTests
{
    private readonly ConcretePrimeService _sut = new();

    [TestCase(0)]
    [TestCase(-7)]
    public void CheckIsPrime_NotPositive_Throws(int p)
    {
        Assert.Throws<ArgumentException>(() => _sut.CheckIsPrime(p));
    }

    [TestCase(1)]
    [TestCase(4)]
    [TestCase(9)]
    [TestCase(15)]
    [TestCase(25)]
    [TestCase(49)]      // квадрат простого: проверяет границу цикла i <= sqrt(p)
    [TestCase(7917)]    // 3 * 7 * 13 * 29
    public void CheckIsPrime_NotPrime_ReturnsFalse(int p)
    {
        Assert.That(_sut.CheckIsPrime(p), Is.False);
    }

    [TestCase(2)]       // единственное чётное простое
    [TestCase(3)]
    [TestCase(5)]
    [TestCase(7)]
    [TestCase(97)]
    [TestCase(7919)]
    public void CheckIsPrime_Prime_ReturnsTrue(int p)
    {
        Assert.That(_sut.CheckIsPrime(p), Is.True);
    }
}
