using Efrpg;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     Indexes must come out so that a migration built from the model recreates them as they are in the database.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class IndexMigrationFidelityTests
    {
        private StaticStateSnapshot _snapshot;
        private string _generated;

        [OneTimeSetUp]
        public void GenerateOnce()
        {
            _snapshot = StaticStateSnapshot.Capture();
            DocSampleRunner.Pristine = _snapshot;
            _generated = DocSampleRunner.GenerateFromPayload(Payload, () => Settings.DatabaseType = DatabaseType.PostgreSQL);
        }

        [OneTimeTearDown]
        public void RestoreStaticState()
        {
            _snapshot.Restore();
        }

        [Test]
        public void GenerateCode_TwoIndexesOnTheSameColumns_NamesEachInItsHasIndexCall()
        {
            // HasIndex(x => x.CreatedAt) returns the same unnamed index both times, so the second HasDatabaseName renamed
            // the first and the model kept one index.
            Assert.That(_generated, Does.Contain(@"builder.HasIndex(x => x.CreatedAt, ""ix_order_created_at"");"));
            Assert.That(_generated, Does.Contain(@"builder.HasIndex(x => x.CreatedAt, ""ix_order_unshipped"").HasFilter(@""(shipped_at IS NULL)"");"));
        }

        [Test]
        public void GenerateCode_UniqueIndexWithAnExpressionKeyColumn_IsNotGenerated()
        {
            // UNIQUE (tenant_id, lower(email)) arrives with only tenant_id: the expression has no column. Generating what is
            // left would make tenant_id unique on its own.
            Assert.That(_generated, Does.Not.Contain("ix_order_tenant_email"));
        }

        private static string Column(int ordinal, string name, bool isNullable = false, bool primaryKey = false)
        {
            return $@"<Row schemaName=""public"" tableName=""order"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""bigint"" " +
                   $@"isNullable=""{Bool(isNullable)}"" maxLength=""0"" precision=""19"" scale=""0"" dateTimePrecision=""0"" isIdentity=""{Bool(primaryKey)}"" isComputed=""false"" " +
                   $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""{Bool(primaryKey)}"" primaryKey=""{Bool(primaryKey)}"" primaryKeyOrdinal=""{(primaryKey ? 1 : 0)}"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string Index(string name, int keyOrdinal, string column, int columnCount, bool isUnique, bool isPrimaryKey, string filter = "")
        {
            return $@"<Row schema=""public"" tableName=""order"" indexName=""{name}"" keyOrdinal=""{keyOrdinal}"" columnName=""{column}"" columnCount=""{columnCount}"" " +
                   $@"isUnique=""{Bool(isUnique)}"" isPrimaryKey=""{Bool(isPrimaryKey)}"" isUniqueConstraint=""false"" isClustered=""false"" filterDefinition=""{filter}"" includedColumns="""" />";
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        private static readonly string Payload =
            @"<EfrpgResult schemaVersion=""2"" toolVersion=""1.1.0"" defaultSchema=""public"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""true"" " +
            @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
            @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
            "<Tables>" +
            Column(1, "id", primaryKey: true) + Column(2, "created_at") + Column(3, "shipped_at", isNullable: true) + Column(4, "tenant_id") +
            "</Tables><ForeignKeys /><Indexes>" +
            Index("order_pkey", 1, "id", 1, true, true) +
            Index("ix_order_created_at", 1, "created_at", 1, false, false) +
            Index("ix_order_unshipped", 1, "created_at", 1, false, false, "(shipped_at IS NULL)") +
            Index("ix_order_tenant_email", 1, "tenant_id", 2, true, false) +
            "</Indexes><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
