#if DEBUG
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Generator.Tests.Common;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using V10EfrpgTest;

namespace Tester.Integration.EFCore10
{
    /// <summary>
    ///     The fake context and its DbSets have to behave as EF does on the paths a unit test leans on: which exception
    ///     comes back, what Find() makes of its arguments, and whether a call works at all. Each test here is something
    ///     the fake used to get wrong (issue 912), and each expectation was checked against EF Core itself.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class FakeDbContextTests
    {
        private FakeV10EfrpgTestDbContext _fake = null!;

        [SetUp]
        public void SetUp()
        {
            _fake = new FakeV10EfrpgTestDbContext();
            _fake.A.AddRange(
                new A { AId = 1, C1 = 2, C2 = 3 },
                new A { AId = 4, C1 = 5, C2 = 6 },
                new A { AId = 7, C1 = 5, C2 = 8 });
            _fake.Attendees.Add(new Attendee { AttendeeId = 1, Lastname = "Smith", Firstname = "Jo" });
            _fake.PkOrdinalTests.Add(new PkOrdinalTest { C1 = 10, C2 = 20, C3 = 30 });
        }

        [TearDown]
        public void TearDown()
        {
            _fake.Dispose();
        }

        // ---------------------------------------------------------------- Async operators fail the way EF's do

        [Test]
        public async Task SingleAsync_OneMatch_ReturnsTheEntity()
        {
            var result = await _fake.A.SingleAsync(x => x.AId == 4);

            Assert.That(result.C2, Is.EqualTo(6));
        }

        [Test]
        public void SingleAsync_NoMatch_ThrowsInvalidOperationException()
        {
            Assert.That(async () => await _fake.A.SingleAsync(x => x.AId == 99), Throws.InvalidOperationException);
        }

        [Test]
        public void FirstAsync_NoMatch_ThrowsInvalidOperationException()
        {
            Assert.That(async () => await _fake.A.FirstAsync(x => x.AId == 99), Throws.InvalidOperationException);
        }

        [Test]
        public void SingleOrDefaultAsync_MoreThanOneMatch_ThrowsInvalidOperationException()
        {
            Assert.That(async () => await _fake.A.SingleOrDefaultAsync(x => x.C1 == 5), Throws.InvalidOperationException);
        }

        [Test]
        public void SingleAsync_NoMatch_PutsTheFailureInTheTaskRatherThanThrowing()
        {
            var task = _fake.A.SingleAsync(x => x.AId == 99);

            Assert.That(task.Exception?.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void CountAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            var cancelled = new CancellationToken(true);

            Assert.That(async () => await _fake.A.CountAsync(cancelled), Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public void ToListAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            var cancelled = new CancellationToken(true);

            Assert.That(async () => await _fake.A.ToListAsync(cancelled), Throws.InstanceOf<OperationCanceledException>());
        }

        // ---------------------------------------------------------------- Find

        [Test]
        public void Find_CompositeKeyValuesInKeyOrder_ReturnsTheEntity()
        {
            // The key is (C3, C1), although the class declares C1 first.
            var result = _fake.PkOrdinalTests.Find(30, 10);

            Assert.That(result?.C2, Is.EqualTo(20));
        }

        [Test]
        public void Find_CompositeKeyValuesInDeclarationOrder_ReturnsNull()
        {
            var result = _fake.PkOrdinalTests.Find(10, 30);

            Assert.That(result, Is.Null);
        }

        [Test]
        public void Find_KeyValueOfTheRightType_ReturnsTheEntity()
        {
            var result = _fake.Attendees.Find(1L);

            Assert.That(result?.Lastname, Is.EqualTo("Smith"));
        }

        [Test]
        public void Find_KeyValueOfTheWrongType_ThrowsArgumentException()
        {
            // AttendeeId is a long. EF does not convert the int, and does not quietly find nothing either.
            Assert.That(() => _fake.Attendees.Find(1), Throws.ArgumentException);
        }

        [Test]
        public void Find_TooManyKeyValues_ThrowsArgumentException()
        {
            Assert.That(() => _fake.Attendees.Find(1L, 2L), Throws.ArgumentException);
        }

        [Test]
        public void Find_NullKeyValues_ReturnsNull()
        {
            var result = _fake.Attendees.Find((object?[]?) null);

            Assert.That(result, Is.Null);
        }

        [Test]
        public void Find_NullKeyValue_ReturnsNull()
        {
            var result = _fake.Attendees.Find(new object?[] { null });

            Assert.That(result, Is.Null);
        }

        [Test]
        public async Task FindAsync_TokenPassedAsTheLastValue_ReturnsTheEntity()
        {
            // FindAsync(id, token) binds to the params overload. EF takes the token back off the end.
            var result = await _fake.Attendees.FindAsync(1L, CancellationToken.None);

            Assert.That(result?.Lastname, Is.EqualTo("Smith"));
        }

        [Test]
        public void FindAsync_CancelledToken_ThrowsOperationCanceledException()
        {
            var cancelled = new CancellationToken(true);

            Assert.That(async () => await _fake.Attendees.FindAsync(new object[] { 1L }, cancelled), Throws.InstanceOf<OperationCanceledException>());
        }

        // ---------------------------------------------------------------- Async members do not hop threads

        [Test]
        public async Task FindAsync_NotYetAwaited_HasAlreadyCompleted()
        {
            var pending = _fake.Attendees.FindAsync(1L);
            var completedBeforeAwaiting = pending.IsCompletedSuccessfully;
            await pending;

            Assert.That(completedBeforeAwaiting, Is.True);
        }

        [Test]
        public async Task AddAsync_NotYetAwaited_HasAddedOnTheCallingThread()
        {
            var callingThread = Environment.CurrentManagedThreadId;
            var addedOnThread = 0;
            Rows(_fake.A).CollectionChanged += (_, _) => addedOnThread = Environment.CurrentManagedThreadId;

            var pending = _fake.A.AddAsync(new A { AId = 100 });
            var addedOnThreadBeforeAwaiting = addedOnThread;
            await pending;

            Assert.That(addedOnThreadBeforeAwaiting, Is.EqualTo(callingThread));
        }

        [Test]
        public async Task AddRangeAsync_NotYetAwaited_HasAddedOnTheCallingThread()
        {
            var callingThread = Environment.CurrentManagedThreadId;
            var addedOnThread = 0;
            Rows(_fake.A).CollectionChanged += (_, _) => addedOnThread = Environment.CurrentManagedThreadId;

            var pending = _fake.A.AddRangeAsync(new A { AId = 100 }, new A { AId = 101 });
            var addedOnThreadBeforeAwaiting = addedOnThread;
            await pending;

            Assert.That(addedOnThreadBeforeAwaiting, Is.EqualTo(callingThread));
        }

        [Test]
        public async Task AddAsync_CancelledToken_StillAddsAsEfDoes()
        {
            var cancelled = new CancellationToken(true);

            await _fake.A.AddAsync(new A { AId = 100 }, cancelled);

            Assert.That(_fake.A.Count(), Is.EqualTo(4));
        }

        // ---------------------------------------------------------------- Changing a DbSet while looping over it

        [Test]
        public void Remove_WhileEnumeratingAQueryOnTheSameDbSet_RemovesWithoutThrowing()
        {
            foreach (var a in _fake.A.Where(x => x.C1 == 5))
                _fake.A.Remove(a);

            Assert.That(_fake.A.Select(x => x.AId), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Add_WhileEnumeratingTheDbSet_AddsWithoutThrowing()
        {
            foreach (var a in _fake.A)
                _fake.A.Add(new A { AId = a.AId + 100 });

            Assert.That(_fake.A.Count(), Is.EqualTo(6));
        }

        [Test]
        public async Task Remove_WhileAsyncEnumeratingTheDbSet_RemovesWithoutThrowing()
        {
            await foreach (var a in _fake.A.AsAsyncEnumerable())
                _fake.A.Remove(a);

            Assert.That(_fake.A.Count(), Is.Zero);
        }

        // ---------------------------------------------------------------- Bulk operations say why they cannot run

        [Test]
        public void ExecuteDelete_OnAFakeDbSet_ThrowsNotSupportedException()
        {
            Assert.That(() => _fake.A.Where(x => x.C1 == 5).ExecuteDelete(), Throws.TypeOf<NotSupportedException>());
        }

        [Test]
        public void ExecuteDeleteAsync_OnAFakeDbSet_ThrowsNotSupportedException()
        {
            Assert.That(async () => await _fake.A.Where(x => x.C1 == 5).ExecuteDeleteAsync(), Throws.TypeOf<NotSupportedException>());
        }

        [Test]
        public void ExecuteUpdate_OnAFakeDbSet_ThrowsNotSupportedException()
        {
            Assert.That(() => _fake.A.Where(x => x.C1 == 5).ExecuteUpdate(s => s.SetProperty(x => x.C2, 0)), Throws.TypeOf<NotSupportedException>());
        }

        // ---------------------------------------------------------------- The context's own Add, Remove, Update, Find

        [Test]
        public void Add_Entity_AddsItToItsDbSet()
        {
            _fake.Add(new A { AId = 100 });

            Assert.That(_fake.A.Count(), Is.EqualTo(4));
        }

        [Test]
        public void Add_EntityTypedAsObject_AddsItToItsDbSet()
        {
            object entity = new Attendee { AttendeeId = 2, Lastname = "Jones", Firstname = "Al" };

            _fake.Add(entity);

            Assert.That(_fake.Attendees.Count(), Is.EqualTo(2));
        }

        [Test]
        public void Add_ClassDerivedFromAnEntity_AddsItToTheDbSetOfItsBaseType()
        {
            object entity = new DerivedA { AId = 100 };

            _fake.Add(entity);

            Assert.That(_fake.A.Count(), Is.EqualTo(4));
        }

        [Test]
        public void Add_TypeThatIsNotInTheContext_ThrowsInvalidOperationException()
        {
            Assert.That(() => _fake.Add(new NotAnEntity()), Throws.InvalidOperationException);
        }

        [Test]
        public void Add_NullTypedAsObject_ThrowsArgumentNullException()
        {
            Assert.That(() => _fake.Add((object) null!), Throws.ArgumentNullException);
        }

        [Test]
        public async Task AddAsync_Entity_AddsItToItsDbSet()
        {
            await _fake.AddAsync(new A { AId = 100 });

            Assert.That(_fake.A.Count(), Is.EqualTo(4));
        }

        [Test]
        public async Task AddAsync_EntityTypedAsObject_AddsItToItsDbSet()
        {
            object entity = new A { AId = 100 };

            await _fake.AddAsync(entity);

            Assert.That(_fake.A.Count(), Is.EqualTo(4));
        }

        [Test]
        public void AddRange_EntitiesOfDifferentTypes_AddsEachToItsOwnDbSet()
        {
            _fake.AddRange(new A { AId = 100 }, new Attendee { AttendeeId = 2, Lastname = "Jones", Firstname = "Al" });

            Assert.That(new[] { _fake.A.Count(), _fake.Attendees.Count() }, Is.EqualTo(new[] { 4, 2 }));
        }

        [Test]
        public async Task AddRangeAsync_EntitiesOfDifferentTypes_AddsEachToItsOwnDbSet()
        {
            await _fake.AddRangeAsync(new A { AId = 100 }, new Attendee { AttendeeId = 2, Lastname = "Jones", Firstname = "Al" });

            Assert.That(new[] { _fake.A.Count(), _fake.Attendees.Count() }, Is.EqualTo(new[] { 4, 2 }));
        }

        [Test]
        public void AddRange_NullSequence_ThrowsArgumentNullException()
        {
            Assert.That(() => _fake.AddRange((IEnumerable<object>) null!), Throws.ArgumentNullException);
        }

        [Test]
        public void Attach_Entity_AddsItToItsDbSet()
        {
            _fake.Attach(new A { AId = 100 });

            Assert.That(_fake.A.Count(), Is.EqualTo(4));
        }

        [Test]
        public void AttachRange_EntitiesTypedAsObject_AddsThemToTheirDbSet()
        {
            _fake.AttachRange(new A { AId = 100 }, new A { AId = 101 });

            Assert.That(_fake.A.Count(), Is.EqualTo(5));
        }

        [Test]
        public void Remove_Entity_RemovesItFromItsDbSet()
        {
            var entity = _fake.A.Single(x => x.AId == 4);

            _fake.Remove(entity);

            Assert.That(_fake.A.Select(x => x.AId), Is.EqualTo(new[] { 1, 7 }));
        }

        [Test]
        public void Remove_EntityTypedAsObject_RemovesItFromItsDbSet()
        {
            object entity = _fake.A.Single(x => x.AId == 4);

            _fake.Remove(entity);

            Assert.That(_fake.A.Select(x => x.AId), Is.EqualTo(new[] { 1, 7 }));
        }

        [Test]
        public void RemoveRange_QueryOverTheSameDbSet_RemovesEveryMatch()
        {
            _fake.RemoveRange(_fake.A.Where(x => x.C1 == 5));

            Assert.That(_fake.A.Select(x => x.AId), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Update_EntityAlreadyInItsDbSet_LeavesOneCopyOfIt()
        {
            var entity = _fake.A.Single(x => x.AId == 4);

            _fake.Update(entity);

            Assert.That(_fake.A.Count(x => x.AId == 4), Is.EqualTo(1));
        }

        [Test]
        public void UpdateRange_EntityNotYetInItsDbSet_AddsIt()
        {
            _fake.UpdateRange(new A { AId = 100 });

            Assert.That(_fake.A.Count(), Is.EqualTo(4));
        }

        [Test]
        public void Find_EntityTypeAsTypeArgument_ReturnsTheEntity()
        {
            var result = _fake.Find<Attendee>(1L);

            Assert.That(result?.Lastname, Is.EqualTo("Smith"));
        }

        [Test]
        public void Find_EntityTypeAsType_ReturnsTheEntity()
        {
            var result = _fake.Find(typeof(Attendee), 1L) as Attendee;

            Assert.That(result?.Lastname, Is.EqualTo("Smith"));
        }

        [Test]
        public void Find_TypeThatIsNotInTheContext_ThrowsInvalidOperationException()
        {
            Assert.That(() => _fake.Find(typeof(string), 1L), Throws.InvalidOperationException);
        }

        [Test]
        public async Task FindAsync_EntityTypeAsTypeArgument_ReturnsTheEntity()
        {
            var result = await _fake.FindAsync<Attendee>(1L);

            Assert.That(result?.Lastname, Is.EqualTo("Smith"));
        }

        [Test]
        public async Task FindAsync_EntityTypeAsType_ReturnsTheEntity()
        {
            var result = await _fake.FindAsync(typeof(Attendee), 1L) as Attendee;

            Assert.That(result?.Lastname, Is.EqualTo("Smith"));
        }

        [Test]
        public async Task FindAsync_EntityTypeAsTypeWithAToken_ReturnsTheEntity()
        {
            var result = await _fake.FindAsync(typeof(Attendee), new object[] { 1L }, CancellationToken.None) as Attendee;

            Assert.That(result?.Lastname, Is.EqualTo("Smith"));
        }

        // ---------------------------------------------------------------- Stored procedures and functions can be given results

        [Test]
        public void StoredProcedure_OverriddenInADerivedFake_ReturnsTheCannedResult()
        {
            using var fake = new FakeWithCannedResults();

            var result = fake.AddTwoValues(2, 3);

            Assert.That(result, Is.EqualTo(5));
        }

        [Test]
        public void StoredProcedureWithAResultSet_OverriddenInADerivedFake_ReturnsTheCannedRows()
        {
            using var fake = new FakeWithCannedResults();

            // The overload without procResult calls the one that was overridden.
            var result = fake.DboProcDataFromFfrs(1);

            Assert.That(result.Select(x => x.CVID), Is.EqualTo(new[] { 7 }));
        }

        [Test]
        public void TableValuedFunction_OverriddenInADerivedFake_ReturnsTheCannedRows()
        {
            using var fake = new FakeWithCannedResults();

            var result = fake.CsvToInt("1,2,3").Where(x => x.IntValue > 1).ToList();

            Assert.That(result.Select(x => x.IntValue), Is.EqualTo(new int?[] { 2, 3 }));
        }

        [Test]
        public void ScalarValuedFunction_OverriddenInADerivedFake_ReturnsTheCannedValue()
        {
            using var fake = new FakeWithCannedResults();

            var result = fake.UdfNetSale(1, 10m, 0m);

            Assert.That(result, Is.EqualTo(9.99m));
        }

        // The collection a FakeDbSet keeps its rows in, to watch which thread adds to it.
        private static ObservableCollection<TEntity> Rows<TEntity>(DbSet<TEntity> set) where TEntity : class
        {
            return (ObservableCollection<TEntity>) ((System.ComponentModel.IListSource) set).GetList();
        }

        private sealed class DerivedA : A
        {
        }

        private sealed class NotAnEntity
        {
        }

        private sealed class FakeWithCannedResults : FakeV10EfrpgTestDbContext
        {
            public override int AddTwoValues(int? a = null, int? b = null)
            {
                return (a ?? 0) + (b ?? 0);
            }

            public override List<DboProcDataFromFfrsReturnModel> DboProcDataFromFfrs(int? maxId, out int procResult)
            {
                procResult = 0;
                return new List<DboProcDataFromFfrsReturnModel> { new DboProcDataFromFfrsReturnModel { CVID = 7 } };
            }

            public override IQueryable<CsvToIntReturnModel> CsvToInt(string array, string array2 = "")
            {
                return array.Split(',').Select(x => new CsvToIntReturnModel { IntValue = int.Parse(x) }).AsQueryable();
            }

            public override decimal UdfNetSale(int? quantity = null, decimal? listPrice = null, decimal? discount = null)
            {
                return 9.99m;
            }
        }
    }
}
#endif
