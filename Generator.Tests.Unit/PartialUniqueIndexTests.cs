using System.Text.RegularExpressions;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     A unique index with a filter is unique only over the rows the filter keeps, so it says nothing about the table
    ///     as a whole: it must not make a relationship one-to-one, nor stand in for a missing primary key.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class PartialUniqueIndexTests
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
        public void GenerateCode_CompositeForeignKeyCoveredByAFilteredUniqueIndex_IsManyToOne()
        {
            // One open session per user, but any number of ended ones.
            var configuration = Section("public class SessionConfiguration");

            Assert.That(configuration, Does.Contain(".WithMany(b => b.Sessions).HasForeignKey(c => new { c.UserId, c.TenantId })"));
        }

        [Test]
        public void GenerateCode_TableWithoutAPrimaryKeyAndAFilteredUniqueIndex_KeysOnEveryNonNullColumnInstead()
        {
            // Code is unique among live rows only, so it cannot identify a row. With no usable unique index the table
            // falls back to a key made of every non-null column.
            var configuration = Section("public class AuditConfiguration");

            Assert.That(configuration, Does.Contain("builder.HasKey(x => new { x.Code, x.Revision });"));
        }

        private string Section(string start)
        {
            var match = Regex.Match(_generated, Regex.Escape(start) + @".*?\n}\n", RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, start + " was not generated");
            return match.Value;
        }

        private static string Column(string table, int ordinal, string name, bool isNullable = false, bool primaryKey = false)
        {
            return $@"<Row schemaName=""dbo"" tableName=""{table}"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""bigint"" " +
                   $@"isNullable=""{Bool(isNullable)}"" maxLength=""0"" precision=""19"" scale=""0"" dateTimePrecision=""0"" isIdentity=""false"" isComputed=""false"" " +
                   $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""false"" primaryKey=""{Bool(primaryKey)}"" primaryKeyOrdinal=""{(primaryKey ? ordinal : 0)}"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string ForeignKey(string pkColumn, string fkColumn, int ordinal)
        {
            return $@"<Row constraintName=""FK_Session_User"" parentName="""" childName="""" pkSchema=""dbo"" pkTableName=""User"" pkColumn=""{pkColumn}"" " +
                   $@"fkSchema=""dbo"" fkTableName=""Session"" fkColumn=""{fkColumn}"" ordinal=""{ordinal}"" cascadeOnDelete=""false"" isNotEnforced=""false"" hasUniqueConstraint=""false"" />";
        }

        private static string Index(string table, string name, int keyOrdinal, string column, int columnCount, bool isPrimaryKey, string filter = "")
        {
            return $@"<Row schema=""dbo"" tableName=""{table}"" indexName=""{name}"" keyOrdinal=""{keyOrdinal}"" columnName=""{column}"" columnCount=""{columnCount}"" " +
                   $@"isUnique=""true"" isPrimaryKey=""{Bool(isPrimaryKey)}"" isUniqueConstraint=""false"" isClustered=""false"" filterDefinition=""{filter}"" includedColumns="""" />";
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
            Column("User", 1, "Id", primaryKey: true) + Column("User", 2, "TenantId", primaryKey: true) +
            Column("Session", 1, "Id", primaryKey: true) + Column("Session", 2, "UserId") + Column("Session", 3, "TenantId") + Column("Session", 4, "EndedAt", isNullable: true) +
            Column("Audit", 1, "Code") + Column("Audit", 2, "Revision") + Column("Audit", 3, "DeletedAt", isNullable: true) +
            "</Tables><ForeignKeys>" +
            ForeignKey("Id", "UserId", 1) + ForeignKey("TenantId", "TenantId", 2) +
            "</ForeignKeys><Indexes>" +
            Index("User", "PK_User", 1, "Id", 2, true) + Index("User", "PK_User", 2, "TenantId", 2, true) +
            Index("Session", "PK_Session", 1, "Id", 1, true) +
            Index("Session", "UX_Session_Open", 1, "UserId", 2, false, "([EndedAt] IS NULL)") +
            Index("Session", "UX_Session_Open", 2, "TenantId", 2, false, "([EndedAt] IS NULL)") +
            Index("Audit", "UX_Audit_Live", 1, "Code", 1, false, "([DeletedAt] IS NULL)") +
            "</Indexes><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
