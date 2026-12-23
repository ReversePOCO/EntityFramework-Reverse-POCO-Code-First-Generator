using Efrpg;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;
using static Generator.Tests.Unit.PayloadXml;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     Settings.AddExtraForeignKeys is how a relationship the database does not declare gets into the model, and a database
    ///     that declares none at all is the one that needs it most.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class ExtraForeignKeysTests
    {
        private StaticStateSnapshot _snapshot;

        [OneTimeSetUp]
        public void CaptureStaticState()
        {
            _snapshot = StaticStateSnapshot.Capture();
            DocSampleRunner.Pristine = _snapshot;
        }

        [OneTimeTearDown]
        public void RestoreStaticState()
        {
            _snapshot.Restore();
        }

        [Test]
        public void GenerateCode_DatabaseWithNoForeignKeys_StillAddsTheExtraOnes()
        {
            var payload = Result(new[] { Column("Customer", 1, "CustomerId", primaryKeyOrdinal: 1), Column("Invoice", 1, "InvoiceId", primaryKeyOrdinal: 1), Column("Invoice", 2, "CustomerId") });

            var generated = DocSampleRunner.GenerateFromPayload(payload, () => Settings.AddExtraForeignKeys = (filter, generator, foreignKeys, tables) =>
                generator.AddRelationship(filter, foreignKeys, tables, "invoice_to_customer", "dbo", "Customer", "CustomerId", "dbo", "Invoice", "CustomerId", null, null, false));

            Assert.That(ClassStarting(generated, "public class InvoiceConfiguration"),
                Does.Contain("builder.HasOne(a => a.Customer).WithMany(b => b.Invoices).HasForeignKey(c => c.CustomerId)"));
        }
    }
}
