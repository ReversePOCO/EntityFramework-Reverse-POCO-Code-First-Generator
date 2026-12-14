using Efrpg;
using Efrpg.Templates;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     EF cascades a delete by default only when the relationship is required. A nullable foreign key makes it optional,
    ///     so ON DELETE CASCADE on one must be stated, or a migration creates the foreign key without it.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class CascadeDeleteTests
    {
        private StaticStateSnapshot _snapshot;
        private string _efCore;
        private string _ef6;

        [OneTimeSetUp]
        public void GenerateOnce()
        {
            _snapshot = StaticStateSnapshot.Capture();
            DocSampleRunner.Pristine = _snapshot;
            _efCore = DocSampleRunner.GenerateFromPayload(Payload, () => { });
            _snapshot.Restore();
            _ef6 = DocSampleRunner.GenerateFromPayload(Payload, () => Settings.TemplateType = TemplateType.Ef6);
        }

        [OneTimeTearDown]
        public void RestoreStaticState()
        {
            _snapshot.Restore();
        }

        [Test]
        public void GenerateCode_EfCoreCascadeOnANullableForeignKey_StatesTheCascade()
        {
            Assert.That(_efCore, Does.Contain(@".HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Cascade).HasConstraintName(""FK_Order_Customer"");"));
        }

        [Test]
        public void GenerateCode_EfCoreCascadeOnARequiredForeignKey_LeavesItToTheConvention()
        {
            Assert.That(_efCore, Does.Contain(@".HasForeignKey(c => c.OrderId).HasConstraintName(""FK_OrderLine_Order"");"));
        }

        [Test]
        public void GenerateCode_Ef6CascadeOnANullableForeignKey_StatesTheCascade()
        {
            Assert.That(_ef6, Does.Contain(".HasForeignKey(c => c.CustomerId).WillCascadeOnDelete(); // FK_Order_Customer"));
        }

        [Test]
        public void GenerateCode_Ef6CascadeOnARequiredForeignKey_LeavesItToTheConvention()
        {
            Assert.That(_ef6, Does.Contain(".HasForeignKey(c => c.OrderId); // FK_OrderLine_Order"));
        }

        private static string Column(string table, int ordinal, string name, bool isNullable = false, bool primaryKey = false)
        {
            return $@"<Row schemaName=""dbo"" tableName=""{table}"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""bigint"" " +
                   $@"isNullable=""{Bool(isNullable)}"" maxLength=""0"" precision=""19"" scale=""0"" dateTimePrecision=""0"" isIdentity=""{Bool(primaryKey)}"" isComputed=""false"" " +
                   $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""{Bool(primaryKey)}"" primaryKey=""{Bool(primaryKey)}"" primaryKeyOrdinal=""{(primaryKey ? 1 : 0)}"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string ForeignKey(string name, string pkTable, string fkTable, string fkColumn)
        {
            return $@"<Row constraintName=""{name}"" parentName="""" childName="""" pkSchema=""dbo"" pkTableName=""{pkTable}"" pkColumn=""Id"" " +
                   $@"fkSchema=""dbo"" fkTableName=""{fkTable}"" fkColumn=""{fkColumn}"" ordinal=""1"" cascadeOnDelete=""true"" isNotEnforced=""false"" hasUniqueConstraint=""false"" />";
        }

        private static string PrimaryKey(string table)
        {
            return $@"<Row schema=""dbo"" tableName=""{table}"" indexName=""PK_{table}"" keyOrdinal=""1"" columnName=""Id"" columnCount=""1"" " +
                   @"isUnique=""true"" isPrimaryKey=""true"" isUniqueConstraint=""false"" isClustered=""true"" filterDefinition="""" includedColumns="""" />";
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        private static readonly string Payload =
            @"<EfrpgResult schemaVersion=""2"" toolVersion=""1.1.0"" defaultSchema=""dbo"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""true"" " +
            @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
            @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
            "<Tables>" +
            Column("Customer", 1, "Id", primaryKey: true) +
            Column("Order", 1, "Id", primaryKey: true) + Column("Order", 2, "CustomerId", isNullable: true) +
            Column("OrderLine", 1, "Id", primaryKey: true) + Column("OrderLine", 2, "OrderId") +
            "</Tables><ForeignKeys>" +
            ForeignKey("FK_Order_Customer", "Customer", "Order", "CustomerId") +
            ForeignKey("FK_OrderLine_Order", "Order", "OrderLine", "OrderId") +
            "</ForeignKeys><Indexes>" +
            PrimaryKey("Customer") + PrimaryKey("Order") + PrimaryKey("OrderLine") +
            "</Indexes><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
