using System.Text.RegularExpressions;
using Efrpg;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     PostgreSQL only makes a foreign key's name unique within its table, so two tables in one schema can share one,
    ///     and a partition always has the same name as its parent. Grouping foreign keys by schema and name alone took
    ///     the two for one composite key, and both relationships were dropped.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class SharedForeignKeyNameTests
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

        [TestCase("Invoice",  "Invoices")]
        [TestCase("Shipment", "Shipments")]
        public void GenerateCode_TwoTablesWithTheSameForeignKeyName_BothAreConfigured(string entity, string collection)
        {
            var configuration = Section("public class " + entity + "Configuration");

            Assert.That(configuration, Does.Contain("builder.HasOne(a => a.Customer).WithMany(b => b." + collection + ").HasForeignKey(c => c.CustomerId)"));
        }

        [TestCase("Invoice",  "Invoices")]
        [TestCase("Shipment", "Shipments")]
        public void GenerateCode_TwoTablesWithTheSameForeignKeyName_GiveTheParentACollectionEach(string entity, string collection)
        {
            var parent = Section("public class Customer\n");

            Assert.That(parent, Does.Contain("public ICollection<" + entity + "> " + collection + " { get; set; }"));
        }

        [TestCase("Reading",     "Readings")]
        [TestCase("Reading2026", "Reading2026")]
        public void GenerateCode_CompositeForeignKeySharingItsNameWithAPartition_KeepsBothColumnsInOrder(string entity, string collection)
        {
            var configuration = Section("public class " + entity + "Configuration");

            Assert.That(configuration, Does.Contain("builder.HasOne(a => a.Sensor).WithMany(b => b." + collection + ").HasForeignKey(c => new { c.SiteId, c.SensorNo })"));
        }

        private string Section(string start)
        {
            var match = Regex.Match(_generated, Regex.Escape(start) + @".*?\n    }\n", RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, start + " was not generated");
            return match.Value;
        }

        private static string Column(string table, int ordinal, string name, int primaryKeyOrdinal = 0)
        {
            var primaryKey = primaryKeyOrdinal > 0 ? "true" : "false";
            return $@"<Row schemaName=""public"" tableName=""{table}"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""integer"" " +
                   @"isNullable=""false"" maxLength=""0"" precision=""32"" scale=""0"" dateTimePrecision=""0"" isIdentity=""false"" isComputed=""false"" " +
                   $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""false"" primaryKey=""{primaryKey}"" primaryKeyOrdinal=""{primaryKeyOrdinal}"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string ForeignKey(string name, string pkTable, string pkColumn, string fkTable, string fkColumn, int ordinal)
        {
            return $@"<Row constraintName=""{name}"" parentName="""" childName="""" pkSchema=""public"" pkTableName=""{pkTable}"" pkColumn=""{pkColumn}"" " +
                   $@"fkSchema=""public"" fkTableName=""{fkTable}"" fkColumn=""{fkColumn}"" ordinal=""{ordinal}"" cascadeOnDelete=""false"" isNotEnforced=""false"" hasUniqueConstraint=""false"" />";
        }

        private static readonly string Payload =
            @"<EfrpgResult schemaVersion=""2"" toolVersion=""1.1.0"" defaultSchema=""public"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""true"" " +
            @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
            @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
            "<Tables>" +
            Column("customer", 1, "id", 1) +
            Column("invoice", 1, "id", 1) + Column("invoice", 2, "customer_id") +
            Column("shipment", 1, "id", 1) + Column("shipment", 2, "customer_id") +
            Column("sensor", 1, "site_id", 1) + Column("sensor", 2, "sensor_no", 2) +
            Column("reading", 1, "id", 1) + Column("reading", 2, "site_id") + Column("reading", 3, "sensor_no") +
            Column("reading_2026", 1, "id", 1) + Column("reading_2026", 2, "site_id") + Column("reading_2026", 3, "sensor_no") +
            "</Tables><ForeignKeys>" +
            ForeignKey("fk_customer", "customer", "id", "invoice", "customer_id", 1) +
            ForeignKey("fk_customer", "customer", "id", "shipment", "customer_id", 1) +
            ForeignKey("reading_sensor_fkey", "sensor", "site_id", "reading", "site_id", 1) +
            ForeignKey("reading_sensor_fkey", "sensor", "sensor_no", "reading", "sensor_no", 2) +
            ForeignKey("reading_sensor_fkey", "sensor", "site_id", "reading_2026", "site_id", 1) +
            ForeignKey("reading_sensor_fkey", "sensor", "sensor_no", "reading_2026", "sensor_no", 2) +
            "</ForeignKeys><Indexes /><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
