using Tester.Integration.Ef6.Northwind;

namespace Tester.Integration.Ef6
{
    using System;
    using System.Collections.Generic;
    using System.Data.Entity;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using NUnit.Framework;
    using Generator.Tests.Common;

    [TestFixture]
    [Category(Constants.CI)]
    public class FakeContextTests
    {
        private FakeMyDbContext _fakeContext;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _fakeContext = new FakeMyDbContext { Categories = { new Category { CategoryId = 123, CategoryName = "Flowers" } } };
        }

        [Test]
        public void FirstOrDefault()
        {
            var result = _fakeContext.Categories.FirstOrDefault();
            Assert.IsNotNull(result);
            Assert.AreEqual(123, result.CategoryId);
        }

        [Test]
        public async Task FirstOrDefaultAsync()
        {
            var result = await _fakeContext.Categories.FirstOrDefaultAsync();
            Assert.IsNotNull(result);
            Assert.AreEqual(123, result.CategoryId);
        }

        [Test]
        public void QueryFirstOrDefault()
        {
            var query = from w in _fakeContext.Categories select new { QueriedId = w.CategoryId };
            var result = query.FirstOrDefault();
            Assert.IsNotNull(result);
            Assert.AreEqual(123, result.QueriedId);
        }

        [Test]
        public async Task QueryFirstOrDefaultAsync()
        {
            var query = from w in _fakeContext.Categories select new { QueriedId = w.CategoryId };
            var result = await query.FirstOrDefaultAsync();
            Assert.IsNotNull(result);
            Assert.AreEqual(123, result.QueriedId);
        }

        [Test]
        public void SaveChangesAsync_NotYetAwaited_HasAlreadyCompleted()
        {
            var task = _fakeContext.SaveChangesAsync();

            Assert.That(task.IsCompleted, Is.True);
            Assert.That(task.Result, Is.EqualTo(1));
        }

        [Test]
        public void SaveChangesAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            var cancelled = new CancellationToken(true);

            Assert.That(async () => await _fakeContext.SaveChangesAsync(cancelled), Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public void CustOrderHist_OverriddenInADerivedFake_ReturnsTheCannedRows()
        {
            var fake = new FakeWithCannedResults();

            var result = fake.CustOrderHist("ALFKI");

            Assert.That(result.Select(x => x.ProductName), Is.EqualTo(new[] { "Chai" }));
        }

        // A test supplies a stored procedure's rows by overriding the method, which needs it to be virtual
        private class FakeWithCannedResults : FakeMyDbContext
        {
            public override List<CustOrderHistReturnModel> CustOrderHist(string customerId, out int procResult)
            {
                procResult = 0;
                return new List<CustOrderHistReturnModel> { new CustOrderHistReturnModel { ProductName = "Chai", Total = 3 } };
            }
        }
    }
}