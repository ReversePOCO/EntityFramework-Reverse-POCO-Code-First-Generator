using System.Text.RegularExpressions;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     A table without a primary key takes one from a unique index. The key has to be the whole of one index: part of
    ///     an index is not unique, so EF would refuse to track two rows that share it.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class InferredPrimaryKeyTests
    {
        private StaticStateSnapshot _snapshot;
        private string _generated;

        [OneTimeSetUp]
        public void GenerateOnce()
        {
            _snapshot = StaticStateSnapshot.Capture();
            DocSampleRunner.Pristine = _snapshot;
            _generated = DocSampleRunner.GenerateFromPayload(Payload, () => { });
        }

        [OneTimeTearDown]
        public void RestoreStaticState()
        {
            _snapshot.Restore();
        }

        [Test]
        public void GenerateCode_TwoUniqueIndexesWithTheSameColumnCount_KeysOnEveryColumnOfTheFirst()
        {
            Assert.That(Section("Price"), Does.Contain("builder.HasKey(x => new { x.ProductId, x.RegionId });"));
        }

        [Test]
        public void GenerateCode_UniqueIndexWithANullableColumn_IsNotUsedAsTheKey()
        {
            // With no usable unique index the table falls back to a key made of every non-null column.
            Assert.That(Section("Rate"), Does.Contain("builder.HasKey(x => new { x.TenantId, x.Amount });"));
        }

        [Test]
        public void GenerateCode_SmallestUniqueIndexHasANullableColumn_KeysOnTheNextOne()
        {
            Assert.That(Section("Badge"), Does.Contain("builder.HasKey(x => new { x.SiteId, x.Number });"));
        }

        [Test]
        public void GenerateCode_SingleColumnUniqueIndex_IsStillPreferredToAWiderOne()
        {
            Assert.That(Section("Token"), Does.Contain("builder.HasKey(x => x.Hash);"));
        }

        private string Section(string entity)
        {
            var start = "public class " + entity + "Configuration";
            var match = Regex.Match(_generated, Regex.Escape(start) + @".*?\n    }\n", RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, start + " was not generated");
            return match.Value;
        }

        private static string Column(string table, int ordinal, string name, bool isNullable = false)
        {
            return $@"<Row schemaName=""dbo"" tableName=""{table}"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""bigint"" " +
                   $@"isNullable=""{(isNullable ? "true" : "false")}"" maxLength=""0"" precision=""19"" scale=""0"" dateTimePrecision=""0"" isIdentity=""false"" isComputed=""false"" " +
                   @"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""false"" primaryKey=""false"" primaryKeyOrdinal=""0"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string UniqueIndex(string table, string name, int keyOrdinal, string column, int columnCount)
        {
            return $@"<Row schema=""dbo"" tableName=""{table}"" indexName=""{name}"" keyOrdinal=""{keyOrdinal}"" columnName=""{column}"" columnCount=""{columnCount}"" " +
                   @"isUnique=""true"" isPrimaryKey=""false"" isUniqueConstraint=""false"" isClustered=""false"" filterDefinition="""" includedColumns="""" />";
        }

        private static readonly string Payload =
            @"<EfrpgResult schemaVersion=""2"" toolVersion=""1.1.0"" defaultSchema=""dbo"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""true"" " +
            @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
            @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
            "<Tables>" +
            Column("Price", 1, "ProductId") + Column("Price", 2, "RegionId") + Column("Price", 3, "Sku") + Column("Price", 4, "Channel") +
            Column("Rate", 1, "TenantId") + Column("Rate", 2, "Code", isNullable: true) + Column("Rate", 3, "Amount") +
            Column("Badge", 1, "Serial", isNullable: true) + Column("Badge", 2, "SiteId") + Column("Badge", 3, "Number") + Column("Badge", 4, "Colour") +
            Column("Token", 1, "UserId") + Column("Token", 2, "Name") + Column("Token", 3, "Hash") +
            "</Tables><ForeignKeys /><Indexes>" +
            UniqueIndex("Price", "UX_Price_Region", 1, "ProductId", 2) + UniqueIndex("Price", "UX_Price_Region", 2, "RegionId", 2) +
            UniqueIndex("Price", "UX_Price_Sku", 1, "Sku", 2) + UniqueIndex("Price", "UX_Price_Sku", 2, "Channel", 2) +
            UniqueIndex("Rate", "UX_Rate", 1, "TenantId", 2) + UniqueIndex("Rate", "UX_Rate", 2, "Code", 2) +
            UniqueIndex("Badge", "UX_Badge_Number", 1, "SiteId", 2) + UniqueIndex("Badge", "UX_Badge_Number", 2, "Number", 2) +
            UniqueIndex("Badge", "UX_Badge_Serial", 1, "Serial", 1) +
            UniqueIndex("Token", "UX_Token_Name", 1, "UserId", 2) + UniqueIndex("Token", "UX_Token_Name", 2, "Name", 2) +
            UniqueIndex("Token", "UX_Token_Hash", 1, "Hash", 1) +
            "</Indexes><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
