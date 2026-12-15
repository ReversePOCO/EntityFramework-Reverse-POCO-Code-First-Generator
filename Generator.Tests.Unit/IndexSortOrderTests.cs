using System.Linq;
using System.Text.RegularExpressions;
using Efrpg;
using Efrpg.Readers;
using Efrpg.Templates;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     #909 and #906. A descending key column and a partial index's predicate are part of the index, and an EF Core
    ///     migration builds exactly what the configuration describes, so both have to be stated: IsDescending with one
    ///     value per key column, and HasFilter. The efrpg tool reports the sort order from wire schema version 5, and the
    ///     PostgreSQL and SQLite predicates too; SQL Server's predicate has always been sent.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    [Category(Constants.CI)]
    public class IndexSortOrderTests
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
        public void Read_IndexRowWithIsDescending_IsParsed()
        {
            var result = EfrpgResultXmlReader.Read(Payload(DatabaseType.SqlServer));

            var sortOrder = result.Indexes
                .Where(x => x.IndexName == "IX_FulfilmentOrder_Customer_Created")
                .OrderBy(x => x.KeyOrdinal)
                .Select(x => x.IsDescending);

            Assert.That(sortOrder, Is.EqualTo(new[] { false, true }));
        }

        [Test]
        public void Read_ToolBeforeSchemaVersion5_ReadsAsAscending()
        {
            var result = EfrpgResultXmlReader.Read(Payload(DatabaseType.SqlServer).Replace(@" isDescending=""true""", string.Empty));

            Assert.That(result.Indexes.Select(x => x.IsDescending), Has.All.False);
        }

        [TestCase(TemplateType.EfCore8)]
        [TestCase(TemplateType.EfCore10)]
        public void GenerateCode_DescendingSecondKeyColumn_StatesTheOrderOfEveryKeyColumn(TemplateType templateType)
        {
            var configuration = Configuration(DatabaseType.SqlServer, templateType);

            Assert.That(configuration, Does.Contain(
                @"builder.HasIndex(x => new { x.CustomerId, x.CreatedAt }, ""IX_FulfilmentOrder_Customer_Created"").IsDescending(false, true);"));
        }

        [Test]
        public void GenerateCode_SingleDescendingColumn_IsDescending()
        {
            var configuration = Configuration(DatabaseType.SqlServer, TemplateType.EfCore8);

            Assert.That(configuration, Does.Contain(@"builder.HasIndex(x => x.CreatedAt, ""IX_FulfilmentOrder_CreatedAt"").IsDescending(true);"));
        }

        [Test]
        public void GenerateCode_AscendingIndex_SaysNothingAboutSortOrder()
        {
            var configuration = Configuration(DatabaseType.SqlServer, TemplateType.EfCore8);

            Assert.That(configuration, Does.Contain(@"builder.HasIndex(x => x.ShippedAt, ""IX_FulfilmentOrder_ShippedAt"").HasFilter(@""([ShippedAt] IS NOT NULL)"");"));
        }

        [Test]
        public void GenerateCode_PostgreSqlPartialIndex_HasFilter()
        {
            var configuration = Configuration(DatabaseType.PostgreSQL, TemplateType.EfCore8);

            Assert.That(configuration, Does.Contain(@"builder.HasIndex(x => x.ShippedAt, ""IX_FulfilmentOrder_ShippedAt"").HasFilter(@""(shipped_at IS NOT NULL)"");"));
        }

        [Test]
        public void GenerateCode_SQLitePartialDescendingIndex_HasBoth()
        {
            var configuration = Configuration(DatabaseType.SQLite, TemplateType.EfCore8);

            Assert.That(configuration, Does.Contain(
                @"builder.HasIndex(x => new { x.CustomerId, x.CreatedAt }, ""IX_FulfilmentOrder_Customer_Created"").IsDescending(false, true);"));
            Assert.That(configuration, Does.Contain(@".HasFilter(@""ShippedAt IS NOT NULL"");"));
        }

        [Test]
        public void GenerateCode_Ef6_HasNoSortOrder()
        {
            var generated = DocSampleRunner.GenerateFromPayload(Payload(DatabaseType.SqlServer), () =>
            {
                Settings.DatabaseType = DatabaseType.SqlServer;
                Settings.TemplateType = TemplateType.Ef6;
            });

            Assert.That(generated, Does.Not.Contain("IsDescending"));
        }

        private static string Configuration(DatabaseType databaseType, TemplateType templateType)
        {
            var generated = DocSampleRunner.GenerateFromPayload(Payload(databaseType), () =>
            {
                Settings.DatabaseType = databaseType;
                Settings.TemplateType = templateType;
            });

            var match = Regex.Match(generated, @"public class FulfilmentOrderConfiguration.*?\n}\n", RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, "FulfilmentOrderConfiguration was not generated");
            return match.Value;
        }

        private static string Payload(DatabaseType databaseType)
        {
            var schema = databaseType == DatabaseType.PostgreSQL ? "public" : databaseType == DatabaseType.SQLite ? "main" : "dbo";
            var filter = databaseType == DatabaseType.PostgreSQL ? "(shipped_at IS NOT NULL)" : databaseType == DatabaseType.SQLite ? "ShippedAt IS NOT NULL" : "([ShippedAt] IS NOT NULL)";
            var integer = databaseType == DatabaseType.PostgreSQL ? "int4" : databaseType == DatabaseType.SQLite ? "integer" : "int";
            var dateTime = databaseType == DatabaseType.PostgreSQL ? "timestamp" : "datetime";

            string Column(int ordinal, string name, string typeName, bool isNullable = false, bool primaryKey = false)
            {
                return $@"<Row schemaName=""{schema}"" tableName=""FulfilmentOrder"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""{typeName}"" " +
                       $@"isNullable=""{Bool(isNullable)}"" maxLength=""0"" precision=""0"" scale=""0"" dateTimePrecision=""0"" isIdentity=""false"" isComputed=""false"" " +
                       $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""false"" primaryKey=""{Bool(primaryKey)}"" primaryKeyOrdinal=""{(primaryKey ? 1 : 0)}"" " +
                       @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
            }

            string Index(string name, int keyOrdinal, string column, int columnCount, bool isPrimaryKey = false, bool isDescending = false, string filterDefinition = "")
            {
                return $@"<Row schema=""{schema}"" tableName=""FulfilmentOrder"" indexName=""{name}"" keyOrdinal=""{keyOrdinal}"" columnName=""{column}"" columnCount=""{columnCount}"" " +
                       $@"isUnique=""{Bool(isPrimaryKey)}"" isPrimaryKey=""{Bool(isPrimaryKey)}"" isUniqueConstraint=""false"" isClustered=""false"" filterDefinition=""{filterDefinition}"" " +
                       $@"includedColumns="""" isDescending=""{Bool(isDescending)}"" />";
            }

            return $@"<EfrpgResult schemaVersion=""5"" toolVersion=""1.5.0"" defaultSchema=""{schema}"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""false"" " +
                   @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
                   @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
                   "<Tables>" +
                   Column(1, "Id", integer, primaryKey: true) + Column(2, "CustomerId", integer) + Column(3, "CreatedAt", dateTime) +
                   Column(4, "ShippedAt", dateTime, isNullable: true) +
                   "</Tables><ForeignKeys /><Indexes>" +
                   Index("PK_FulfilmentOrder", 1, "Id", 1, isPrimaryKey: true) +
                   Index("IX_FulfilmentOrder_Customer_Created", 1, "CustomerId", 2) +
                   Index("IX_FulfilmentOrder_Customer_Created", 2, "CreatedAt", 2, isDescending: true) +
                   Index("IX_FulfilmentOrder_CreatedAt", 1, "CreatedAt", 1, isDescending: true) +
                   Index("IX_FulfilmentOrder_ShippedAt", 1, "ShippedAt", 1, filterDefinition: filter) +
                   "</Indexes><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }
    }
}
