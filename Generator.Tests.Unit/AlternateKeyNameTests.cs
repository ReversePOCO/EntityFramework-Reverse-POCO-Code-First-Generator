using System.Text.RegularExpressions;
using Efrpg;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     A foreign key that references a unique constraint makes EF Core create an alternate key for it, which it names
    ///     AK_table_columns unless told otherwise (#910). A migration then creates a constraint the database does not have.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class AlternateKeyNameTests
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
        public void GenerateCode_UniqueConstraintAForeignKeyReferences_IsAnAlternateKeyWithTheDatabaseName()
        {
            var configuration = Section("public class ProductUnitConfiguration");

            Assert.That(configuration, Does.Contain(@"builder.HasAlternateKey(x => new { x.Id, x.ProductId }).HasName(""uq_product_unit_id_product"");"));
        }

        [Test]
        public void GenerateCode_UniqueConstraintAForeignKeyReferences_IsNotAlsoAUniqueIndex()
        {
            // The alternate key is the constraint. A unique index as well would give the migration two objects, and in
            // PostgreSQL two relations with the same name.
            Assert.That(_generated, Does.Not.Contain(@"""uq_product_unit_id_product"").IsUnique()"));
        }

        [Test]
        public void GenerateCode_UniqueConstraintNoForeignKeyReferences_StaysAUniqueIndex()
        {
            // EF Core does not let an alternate key's values change, so only a referenced constraint becomes one.
            var configuration = Section("public class ProductUnitConfiguration");

            Assert.That(configuration, Does.Contain(@"builder.HasIndex(x => x.Code, ""uq_product_unit_code"").IsUnique();"));
        }

        private string Section(string start)
        {
            var match = Regex.Match(_generated, Regex.Escape(start) + @".*?\n}\n", RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, start + " was not generated");
            return match.Value;
        }

        private static string Column(string table, int ordinal, string name, bool primaryKey = false)
        {
            return $@"<Row schemaName=""public"" tableName=""{table}"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""bigint"" " +
                   $@"isNullable=""false"" maxLength=""0"" precision=""19"" scale=""0"" dateTimePrecision=""0"" isIdentity=""{Bool(primaryKey)}"" isComputed=""false"" " +
                   $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""{Bool(primaryKey)}"" primaryKey=""{Bool(primaryKey)}"" primaryKeyOrdinal=""{(primaryKey ? 1 : 0)}"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string ForeignKey(string pkColumn, string fkColumn, int ordinal)
        {
            return $@"<Row constraintName=""stock_product_unit_fkey"" parentName="""" childName="""" pkSchema=""public"" pkTableName=""product_unit"" pkColumn=""{pkColumn}"" " +
                   $@"fkSchema=""public"" fkTableName=""stock"" fkColumn=""{fkColumn}"" ordinal=""{ordinal}"" cascadeOnDelete=""false"" isNotEnforced=""false"" hasUniqueConstraint=""false"" />";
        }

        private static string Index(string table, string name, int keyOrdinal, string column, int columnCount, bool isPrimaryKey)
        {
            return $@"<Row schema=""public"" tableName=""{table}"" indexName=""{name}"" keyOrdinal=""{keyOrdinal}"" columnName=""{column}"" columnCount=""{columnCount}"" " +
                   $@"isUnique=""true"" isPrimaryKey=""{Bool(isPrimaryKey)}"" isUniqueConstraint=""{Bool(!isPrimaryKey)}"" isClustered=""false"" filterDefinition="""" includedColumns="""" />";
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        // The schema in #910: stock references product_unit through (id, product_id), a unique constraint rather than the
        // primary key. uq_product_unit_code is a unique constraint nothing references.
        private static readonly string Payload =
            @"<EfrpgResult schemaVersion=""2"" toolVersion=""1.1.0"" defaultSchema=""public"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""true"" " +
            @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
            @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
            "<Tables>" +
            Column("product_unit", 1, "id", primaryKey: true) + Column("product_unit", 2, "product_id") + Column("product_unit", 3, "code") +
            Column("stock", 1, "id", primaryKey: true) + Column("stock", 2, "product_unit_id") + Column("stock", 3, "product_id") +
            "</Tables><ForeignKeys>" +
            ForeignKey("id", "product_unit_id", 1) + ForeignKey("product_id", "product_id", 2) +
            "</ForeignKeys><Indexes>" +
            Index("product_unit", "product_unit_pkey", 1, "id", 1, true) +
            Index("product_unit", "uq_product_unit_id_product", 1, "id", 2, false) + Index("product_unit", "uq_product_unit_id_product", 2, "product_id", 2, false) +
            Index("product_unit", "uq_product_unit_code", 1, "code", 1, false) +
            Index("stock", "stock_pkey", 1, "id", 1, true) +
            "</Indexes><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
