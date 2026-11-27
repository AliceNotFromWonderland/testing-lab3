using System;
using System.Collections.Generic;
using System.Linq;

using Heaps;
using NUnit.Framework;

namespace UnitTests_for_BMH
{
    /// <summary>
    /// Тесты, которых не хватало в BinaryMaxHeapTests 
    /// </summary>
    [TestFixture]
    public class BinaryMaxHeapAdditionalTests
    {
        // ------------------------------------------------------------------
        // Вспомогательное
        // ------------------------------------------------------------------

        private static BinaryMaxHeap<int> HeapOf(params int[] values)
        {
            var heap = new BinaryMaxHeap<int>();
            heap.Initialize(values);
            return heap;
        }

        private static bool IsMaxHeap(int[] a)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int left = 2 * i + 1, right = left + 1;
                if (left < a.Length && a[left] > a[i]) return false;
                if (right < a.Length && a[right] > a[i]) return false;
            }
            return true;
        }

        private static List<T> Drain<T>(BinaryMaxHeap<T> heap) where T : IComparable<T>
        {
            var result = new List<T>();
            while (!heap.IsEmpty) result.Add(heap.ExtractMax());
            return result;
        }

        /// <summary>Свой тип с IComparable - проверяем, что куча не заточена под int.</summary>
        private sealed class Job : IComparable<Job>
        {
            public int Priority { get; }
            public string Name { get; }
            public Job(int priority, string name) { Priority = priority; Name = name; }
            public int CompareTo(Job other) => Priority.CompareTo(other.Priority);
        }

        // ------------------------------------------------------------------
        // Другие типы данных (в исходных тестах только int)
        // ------------------------------------------------------------------

        [Test]
        public void Strings_AreOrderedByDefaultStringComparer()
        {
            var heap = new BinaryMaxHeap<string>();
            heap.Initialize(new[] { "kiwi", "apple", "pear", "banana" });

            Assert.That(Drain(heap), Is.EqualTo(new[] { "pear", "kiwi", "banana", "apple" }));
        }

        [Test]
        public void CustomComparableType_MaxPriorityComesFirst()
        {
            var heap = new BinaryMaxHeap<Job>();
            heap.Add(new Job(2, "low"));
            heap.Add(new Job(9, "urgent"));
            heap.Add(new Job(5, "normal"));

            Assert.That(heap.Peek().Name, Is.EqualTo("urgent"));
            Assert.That(Drain(heap).Select(j => j.Name), Is.EqualTo(new[] { "urgent", "normal", "low" }));
        }

        [Test]
        public void ExtremeIntValues_AreOrderedCorrectly()
        {
            var heap = HeapOf(0, int.MaxValue, int.MinValue, -1, 1);

            Assert.That(Drain(heap), Is.EqualTo(new[] { int.MaxValue, 1, 0, -1, int.MinValue }));
        }

        [Test]
        public void AllElementsEqual_HeapStaysValidAndKeepsEverything()
        {
            var heap = HeapOf(7, 7, 7, 7, 7, 7, 7, 7, 7);

            Assert.That(IsMaxHeap(heap.ToArray()), Is.True);
            Assert.That(Drain(heap), Is.EqualTo(Enumerable.Repeat(7, 9)));
        }

        // ------------------------------------------------------------------
        // Рост внутреннего массива (ArrayList): граница ёмкости никак не проверялась
        // ------------------------------------------------------------------

        [Test]
        public void CapacityOne_HeapGrowsAutomaticallyWhileAdding()
        {
            var heap = new BinaryMaxHeap<int>(1, null);

            for (int i = 0; i < 100; i++) heap.Add(i);

            Assert.That(heap.Count, Is.EqualTo(100));
            Assert.That(heap.Peek(), Is.EqualTo(99));
        }

        [TestCase(7)]
        [TestCase(8)]   // размер по умолчанию внутреннего массива
        [TestCase(9)]   // первый рост
        [TestCase(16)]
        [TestCase(17)]
        public void AddAroundInternalCapacityBoundaries_KeepsAllElements(int count)
        {
            var heap = new BinaryMaxHeap<int>();

            for (int i = 0; i < count; i++) heap.Add(i);

            Assert.That(heap.Count, Is.EqualTo(count));
            Assert.That(Drain(heap), Is.EqualTo(Enumerable.Range(0, count).Reverse()));
        }

        // ------------------------------------------------------------------
        // Состояния и повторное использование
        // ------------------------------------------------------------------

        [Test]
        public void Peek_AfterClear_Throws()
        {
            var heap = HeapOf(1, 2, 3);
            heap.Clear();

            Assert.Throws<Exception>(() => heap.Peek());
        }

        [Test]
        public void HeapIsUsableAfterBeingDrainedCompletely()
        {
            var heap = HeapOf(3, 1, 2);
            Drain(heap);

            heap.Add(10);
            heap.Add(20);

            Assert.That(Drain(heap), Is.EqualTo(new[] { 20, 10 }));
        }

        [Test]
        public void Initialize_UsesTheComparerOfTheHeap()
        {
            // исходные тесты проверяли только, что компаратор ВЫЗЫВАЕТСЯ, но не результат
            var heap = new BinaryMaxHeap<int>(Comparer<int>.Create((a, b) => b.CompareTo(a)));

            heap.Initialize(new[] { 5, 1, 9, 3 });

            Assert.That(Drain(heap), Is.EqualTo(new[] { 1, 3, 5, 9 }));
        }

        [Test]
        public void Initialize_ThenAdd_KeepsHeapOrdered()
        {
            var heap = HeapOf(4, 8, 6);

            heap.Add(7);
            heap.Add(1);

            Assert.That(Drain(heap), Is.EqualTo(new[] { 8, 7, 6, 4, 1 }));
        }

        // ------------------------------------------------------------------
        // Модельный тест: случайные операции сравниваем с простой эталонной реализацией (List<int>).
        // Ловит ошибки, которые не видны на "ручных" примерах.
        // ------------------------------------------------------------------

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void RandomOperations_BehaveLikeReferenceList(int seed)
        {
            var rng = new Random(seed);
            var heap = new BinaryMaxHeap<int>();
            var model = new List<int>();

            for (int step = 0; step < 400; step++)
            {
                int op = rng.Next(100);
                if (op < 55 || model.Count == 0)
                {
                    int v = rng.Next(-30, 30);
                    heap.Add(v);
                    model.Add(v);
                }
                else if (op < 80)
                {
                    int expected = model.Max();
                    Assert.That(heap.ExtractMax(), Is.EqualTo(expected), "step " + step);
                    model.Remove(expected);
                }
                else if (op < 95)
                {
                    heap.RemoveMax();
                    model.Remove(model.Max());
                }
                else
                {
                    var fresh = Enumerable.Range(0, rng.Next(1, 10)).Select(_ => rng.Next(-30, 30)).ToArray();
                    heap.Initialize(fresh);
                    model = fresh.ToList();
                }

                Assert.That(heap.Count, Is.EqualTo(model.Count), "step " + step);
                Assert.That(IsMaxHeap(heap.ToArray()), Is.True, "step " + step);
                if (model.Count > 0)
                    Assert.That(heap.Peek(), Is.EqualTo(model.Max()), "step " + step);
            }
        }

        // Тесты ниже описывают дефекты BUG-1...BUG-5 (см. отчёт); на исходном коде они падали, дефекты исправлены в BinaryMaxHeap.cs
        [Test]
        public void Initialize_Null_ThrowsArgumentNullException()
        {
            var heap = new BinaryMaxHeap<int>();

            Assert.Throws<ArgumentNullException>(() => heap.Initialize(null));
        }

        [Test]
        public void Initialize_EmptyCollection_ClearsExistingContents()
        {
            var heap = HeapOf(1, 2, 3);

            heap.Initialize(new List<int>());

            Assert.That(heap.IsEmpty, Is.True);
        }

        [Test]
        public void IndexerSet_ValueGreaterThanParentButSmallerThanRoot_KeepsHeapProperty()
        {
            var heap = HeapOf(10, 5, 3, 4, 2);   // [10, 5, 3, 4, 2]

            heap[3] = 7;                          // родитель (индекс 1) равен 5, а 7 > 5

            Assert.That(IsMaxHeap(heap.ToArray()), Is.True);
        }

        [Test]
        public void IndexerSet_ValueSmallerThanChildren_KeepsHeapProperty()
        {
            var heap = HeapOf(10, 9, 8, 7, 6);    // [10, 9, 8, 7, 6]

            heap[1] = 1;                          // у узла остались дети 7 и 6

            Assert.That(IsMaxHeap(heap.ToArray()), Is.True);
        }

        [Test]
        public void Union_OfHeapsWithCustomComparer_PreservesThatOrdering()
        {
            var reversed = Comparer<int>.Create((a, b) => b.CompareTo(a));
            var first = new BinaryMaxHeap<int>(reversed);
            var second = new BinaryMaxHeap<int>(reversed);
            first.Add(5); first.Add(1);
            second.Add(9); second.Add(3);

            var union = new BinaryMaxHeap<int>().Union(ref first, ref second);

            Assert.That(Drain(union), Is.EqualTo(new[] { 1, 3, 5, 9 }));
        }
    }
}
