using Tester.Integration.Ef6.Northwind;

namespace Tester.Integration.Ef6
{
    using System;
    using System.Data.Entity;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using NUnit.Framework;
    using Generator.Tests.Common;

    [TestFixture]
    [Category(Constants.CI)]
    public class FakeDbSetTests
    {
        private FakeMyDbContext _fake;

        [SetUp]
        public void SetUp()
        {
            _fake = new FakeMyDbContext();
            _fake.Categories.Add(new Category { CategoryId = 1, CategoryName = "Flowers" });
            _fake.Categories.Add(new Category { CategoryId = 2, CategoryName = "Trees" });
            _fake.Categories.Add(new Category { CategoryId = 3, CategoryName = "Trees" });
        }

        // The key is given as (ProductId, OrderId), which is not the order OrderDetail declares the two properties in
        private static FakeDbSet<OrderDetail> OrderDetailsKeyedByProductThenOrder()
        {
            return new FakeDbSet<OrderDetail>("ProductId", "OrderId")
            {
                new OrderDetail { OrderId = 10, ProductId = 30, Quantity = 5 }
            };
        }

        [Test]
        public void Find_CompositeKeyValuesInKeyOrder_ReturnsTheEntity()
        {
            var orderDetails = OrderDetailsKeyedByProductThenOrder();

            var result = orderDetails.Find(30, 10);

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Quantity, Is.EqualTo(5));
        }

        [Test]
        public void Find_CompositeKeyValuesInDeclarationOrder_ReturnsNull()
        {
            var orderDetails = OrderDetailsKeyedByProductThenOrder();

            var result = orderDetails.Find(10, 30);

            Assert.That(result, Is.Null);
        }

        [Test]
        public void Find_KeyValueOfTheRightType_ReturnsTheEntity()
        {
            var result = _fake.Categories.Find(2);

            Assert.That(result, Is.Not.Null);
            Assert.That(result.CategoryId, Is.EqualTo(2));
        }

        [Test]
        public void Find_KeyValueOfTheWrongType_ThrowsArgumentException()
        {
            Assert.That(() => _fake.Categories.Find(2L), Throws.ArgumentException);
        }

        [Test]
        public void Find_TooManyKeyValues_ThrowsArgumentException()
        {
            Assert.That(() => _fake.Categories.Find(2, 3), Throws.ArgumentException);
        }

        [Test]
        public void FindAsync_NotYetAwaited_HasAlreadyCompleted()
        {
            var task = _fake.Categories.FindAsync(2);

            Assert.That(task.IsCompleted, Is.True);
            Assert.That(task.Result.CategoryId, Is.EqualTo(2));
        }

        [Test]
        public void FindAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            var cancelled = new CancellationToken(true);

            Assert.That(async () => await _fake.Categories.FindAsync(cancelled, 2), Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public void Remove_WhileEnumeratingTheDbSet_RemovesWithoutThrowing()
        {
            foreach (var category in _fake.Categories)
            {
                if (category.CategoryName == "Trees")
                    _fake.Categories.Remove(category);
            }

            Assert.That(_fake.Categories.Select(x => x.CategoryId), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Remove_WhileEnumeratingAQueryOnTheSameDbSet_RemovesWithoutThrowing()
        {
            foreach (var category in _fake.Categories.Where(x => x.CategoryName == "Trees"))
                _fake.Categories.Remove(category);

            Assert.That(_fake.Categories.Select(x => x.CategoryId), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public async Task Remove_WhileAsyncEnumeratingTheDbSet_RemovesWithoutThrowing()
        {
            await _fake.Categories.ForEachAsync(category =>
            {
                if (category.CategoryName == "Trees")
                    _fake.Categories.Remove(category);
            });

            Assert.That(_fake.Categories.Select(x => x.CategoryId), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Add_WhileEnumeratingTheDbSet_AddsWithoutThrowing()
        {
            foreach (var category in _fake.Categories)
                _fake.Categories.Add(new Category { CategoryId = category.CategoryId + 100, CategoryName = "Copy" });

            Assert.That(_fake.Categories.Count(), Is.EqualTo(6));
        }
    }
}
