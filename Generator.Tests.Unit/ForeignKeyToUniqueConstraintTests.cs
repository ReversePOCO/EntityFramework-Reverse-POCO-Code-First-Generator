using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Efrpg;
using Efrpg.Generators;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     A composite foreign key that references a unique constraint rather than the primary key (#614). Whether it is
    ///     one-to-one is decided by the child: the parent's columns are always unique, because a foreign key can only
    ///     reference a key, so they say nothing about how many children each parent has.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class ForeignKeyToUniqueConstraintTests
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
        public void GenerateCode_CompositeForeignKeyNotUniqueInTheChild_IsManyToOne()
        {
            var configuration = Section("public class Table1Configuration");

            Assert.That(configuration, Does.Contain(".WithMany(b => b.Table1).HasPrincipalKey(p => new { p.Id, p.Num }).HasForeignKey(c => new { c.IdT, c.Num })"));
        }

        [Test]
        public void GenerateCode_CompositeForeignKeyNotUniqueInTheChild_GivesTheParentACollection()
        {
            var entity = Section("public class Table2\n");

            Assert.That(entity, Does.Contain("public ICollection<Table1> Table1 { get; set; }"));
        }

        [Test]
        public void GenerateCode_CompositeForeignKeyThatIsAUniqueConstraintOfTheChild_IsOneToOne()
        {
            var configuration = Section("public class ProfileConfiguration");

            Assert.That(configuration, Does.Contain(".WithOne(b => b.Profile).HasPrincipalKey<Table2>(p => new { p.Id, p.Num }).HasForeignKey<Profile>(c => new { c.Table2Id, c.Table2Num })"));
        }

        [Test]
        public void GenerateCode_CompositeForeignKeyToANullableUniqueConstraint_IsNotGenerated()
        {
            // HasPrincipalKey makes Cc and Dd an alternate key, which EF Core makes required, so it would refuse to track
            // any Lookup row with a null in either column.
            Assert.That(_generated, Does.Not.Contain("FK_LookupUser_Lookup\")"));
        }

        [Test]
        public void GenerateCode_SingleColumnForeignKeyToANullableUniqueConstraint_IsNotGenerated()
        {
            // The same as the composite case, whether or not the child can have more than one row for each parent.
            Assert.That(_generated, Does.Not.Contain("FK_Badge_Person\")"));
            Assert.That(Section("public class Badge\n"), Does.Not.Contain("Person Person"));
        }

        [Test]
        public void GenerateCode_SingleColumnForeignKeyToARequiredUniqueConstraint_IsGenerated()
        {
            Assert.That(_generated, Does.Contain(".HasPrincipalKey(p => p.Code).HasForeignKey(c => c.DeskCode)"));
        }

        [Test]
        public void GenerateCode_ForeignKeyToAHiddenUniqueConstraint_IsNotGenerated()
        {
            // HasPrincipalKey needs a property of the parent, and a hidden column is not one.
            var generated = DocSampleRunner.GenerateFromPayload(Payload, () =>
            {
                var shippedUpdateColumn = Settings.UpdateColumn;
                Settings.UpdateColumn = (column, table, enumDefinitions, jsonMappings) =>
                {
                    shippedUpdateColumn(column, table, enumDefinitions, jsonMappings);
                    if (table.DbName == "Desk" && column.DbName == "Code")
                        column.Hidden = true;
                };
            });

            Assert.That(generated, Does.Not.Contain("p => p.Code"));
            Assert.That(generated, Does.Not.Contain("public Desk Desk"));
        }

        [Test]
        public void GenerateCode_OneToOneToAUniqueConstraintWithATableSuffix_NamesTheParentClass()
        {
            var generated = DocSampleRunner.GenerateFromPayload(Payload, () => Settings.TableSuffix = "Entity");

            Assert.That(generated, Does.Contain("public class Table2Entity\n"));
            Assert.That(generated, Does.Contain(".HasPrincipalKey<Table2Entity>(p => new { p.Id, p.Num }).HasForeignKey<ProfileEntity>("));
        }

        [Test]
        public void GenerateCode_OneToOneToAUniqueConstraintOfARenamedTable_NamesTheParentClass()
        {
            var generated = DocSampleRunner.GenerateFromPayload(Payload, () => Settings.UpdateTable = table =>
            {
                if (table.DbName == "Table2")
                    table.NameHumanCase = "Customer";
            });

            Assert.That(generated, Does.Contain("public class Customer\n"));
            Assert.That(generated, Does.Contain(".HasPrincipalKey<Customer>(p => new { p.Id, p.Num }).HasForeignKey<Profile>("));
        }

        [Test]
        public void GenerateCode_OneToOneToAUniqueIndexThatIsNotAConstraint_NamesTheParentClass()
        {
            // WithOne() has only a generic HasPrincipalKey, and cannot infer the type from the lambda.
            var payload = PayloadXml.Result(
                new[]
                {
                    PayloadXml.Column("Site", 1, "TenantId", primaryKeyOrdinal: 1), PayloadXml.Column("Site", 2, "SiteNo", primaryKeyOrdinal: 2),
                    PayloadXml.Column("Site", 3, "Region"), PayloadXml.Column("Site", 4, "Code"),
                    PayloadXml.Column("Lease", 1, "Id", primaryKeyOrdinal: 1), PayloadXml.Column("Lease", 2, "Region"), PayloadXml.Column("Lease", 3, "Code")
                },
                new[]
                {
                    PayloadXml.ForeignKey("FK_Lease", "Lease", "Region", "Site", "Region"), PayloadXml.ForeignKey("FK_Lease", "Lease", "Code", "Site", "Code", 2)
                },
                new[]
                {
                    PayloadXml.Index("Site", "PK_Site", "TenantId", true, columnCount: 2), PayloadXml.Index("Site", "PK_Site", "SiteNo", true, keyOrdinal: 2, columnCount: 2),
                    PayloadXml.Index("Site", "IX_Site", "Region", columnCount: 2, isConstraint: false),
                    PayloadXml.Index("Site", "IX_Site", "Code", keyOrdinal: 2, columnCount: 2, isConstraint: false),
                    PayloadXml.Index("Lease", "PK_Lease", "Id", true),
                    PayloadXml.Index("Lease", "IX_Lease", "Region", columnCount: 2, isConstraint: false),
                    PayloadXml.Index("Lease", "IX_Lease", "Code", keyOrdinal: 2, columnCount: 2, isConstraint: false)
                });

            var generated = DocSampleRunner.GenerateFromPayload(payload, () => { });

            Assert.That(generated, Does.Contain(".WithOne(b => b.Lease).HasPrincipalKey<Site>(p => new { p.Region, p.Code }).HasForeignKey<Lease>("));
        }

        // Site's primary key is Id, or TenantId and SiteNo. Each case gives it a unique index, and a foreign key to that.
        [TestCase("Id",              "Region,Code", false, ".WithMany(b => b.Leases).HasPrincipalKey(p => new { p.Region, p.Code }).HasForeignKey(c => new { c.Region, c.Code })")]
        [TestCase("TenantId,SiteNo", "Code",        false, ".WithMany(b => b.Leases).HasPrincipalKey(p => p.Code).HasForeignKey(c => c.Code)")]
        [TestCase("TenantId,SiteNo", "SiteNo",      false, ".WithMany(b => b.Leases).HasPrincipalKey(p => p.SiteNo).HasForeignKey(c => c.SiteNo)")]
        [TestCase("TenantId,SiteNo", "SiteNo",      true,  ".WithMany(b => b.Leases).HasPrincipalKey(p => p.SiteNo).HasForeignKey(c => c.SiteNo)")]
        public void GenerateCode_ForeignKeyToAUniqueIndexOfADifferentLengthToThePrimaryKey_IsGenerated(string primaryKey, string unique, bool isConstraint, string expected)
        {
            var generated = GenerateSiteAndLease(primaryKey, unique, unique, isConstraint);

            Assert.That(generated, Does.Contain(expected));
        }

        [Test]
        public void GenerateCode_ForeignKeyToColumnsThatAreNotTheUniqueIndex_IsNotGenerated()
        {
            // MySQL lets a foreign key reference an index that is not unique, and an alternate key on it would be wrong.
            var generated = GenerateSiteAndLease("Id", "TenantId,SiteNo", "Region,Code", false);

            Assert.That(generated, Does.Not.Contain("FK_Lease\")"));
        }

        private static string GenerateSiteAndLease(string primaryKey, string unique, string foreignKey, bool isConstraint)
        {
            var primary = primaryKey.Split(',');
            var indexed = unique.Split(',');
            var referenced = foreignKey.Split(',');
            var site = new[] { "Id", "TenantId", "SiteNo", "Region", "Code" };

            var payload = PayloadXml.Result(
                site.Select((name, n) => PayloadXml.Column("Site", n + 1, name, primaryKeyOrdinal: Array.IndexOf(primary, name) + 1))
                    .Concat(new[] { PayloadXml.Column("Lease", 1, "LeaseId", primaryKeyOrdinal: 1) })
                    .Concat(referenced.Select((name, n) => PayloadXml.Column("Lease", n + 2, name)))
                    .ToArray(),
                referenced.Select((name, n) => PayloadXml.ForeignKey("FK_Lease", "Lease", name, "Site", name, n + 1)).ToArray(),
                primary.Select((name, n) => PayloadXml.Index("Site", "PK_Site", name, true, keyOrdinal: n + 1, columnCount: primary.Length))
                    .Concat(indexed.Select((name, n) => PayloadXml.Index("Site", "UX_Site", name, keyOrdinal: n + 1, columnCount: indexed.Length, isConstraint: isConstraint)))
                    .Concat(new[] { PayloadXml.Index("Lease", "PK_Lease", "LeaseId", true) })
                    .ToArray());

            return DocSampleRunner.GenerateFromPayload(payload, () => { });
        }

        [Test]
        public void CalcRelationship_CompositeRelationshipAddedAsUnique_IsOneToOne()
        {
            // Settings.AddExtraForeignKeys documents isUnique as choosing one-to-one, whatever the child's indexes say.
            var parent = new Table(null, new Schema("dbo"), "Parent", false);
            var child = new Table(null, new Schema("dbo"), "Child", false);
            child.Columns.Add(new Column { DbName = "Id", IsPrimaryKey = true });
            var foreignKey = new ForeignKey("Child", "dbo", "Parent", "dbo", "A", "A", "AddRelationship: Test", "Child", "Parent", 1, false, false, "", "", true)
            {
                IsDeclaredUnique = true
            };
            var fkCols = new List<ColumnAndForeignKey>
            {
                new ColumnAndForeignKey { Column = new Column { DbName = "A" }, ForeignKey = foreignKey },
                new ColumnAndForeignKey { Column = new Column { DbName = "B" }, ForeignKey = foreignKey }
            };
            var pkCols = new List<ColumnAndForeignKey>
            {
                new ColumnAndForeignKey { Column = new Column { DbName = "A", IsPrimaryKey = true }, ForeignKey = foreignKey },
                new ColumnAndForeignKey { Column = new Column { DbName = "B", IsPrimaryKey = true }, ForeignKey = foreignKey }
            };

            var relationship = Efrpg.Generators.Generator.CalcRelationship(parent, child, fkCols, pkCols);

            Assert.That(relationship, Is.EqualTo(Relationship.OneToOne));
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
                   $@"isNullable=""{Bool(isNullable)}"" maxLength=""0"" precision=""19"" scale=""0"" dateTimePrecision=""0"" isIdentity=""{Bool(primaryKey)}"" isComputed=""false"" " +
                   $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""{Bool(primaryKey)}"" primaryKey=""{Bool(primaryKey)}"" primaryKeyOrdinal=""{(primaryKey ? 1 : 0)}"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string ForeignKey(string name, string pkTable, string pkColumn, string fkTable, string fkColumn, int ordinal)
        {
            return $@"<Row constraintName=""{name}"" parentName="""" childName="""" pkSchema=""dbo"" pkTableName=""{pkTable}"" pkColumn=""{pkColumn}"" " +
                   $@"fkSchema=""dbo"" fkTableName=""{fkTable}"" fkColumn=""{fkColumn}"" ordinal=""{ordinal}"" cascadeOnDelete=""false"" isNotEnforced=""false"" hasUniqueConstraint=""false"" />";
        }

        private static string Index(string table, string name, int keyOrdinal, string column, int columnCount, bool isPrimaryKey)
        {
            return $@"<Row schema=""dbo"" tableName=""{table}"" indexName=""{name}"" keyOrdinal=""{keyOrdinal}"" columnName=""{column}"" columnCount=""{columnCount}"" " +
                   $@"isUnique=""true"" isPrimaryKey=""{Bool(isPrimaryKey)}"" isUniqueConstraint=""{Bool(!isPrimaryKey)}"" isClustered=""{Bool(isPrimaryKey)}"" filterDefinition="""" includedColumns="""" />";
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        // Table1 and Table2 are the schema in the issue. Profile's foreign key is also a unique constraint of Profile, so
        // that one really is one-to-one. Lookup's unique constraint is on nullable columns.
        private static readonly string Payload =
            @"<EfrpgResult schemaVersion=""2"" toolVersion=""1.1.0"" defaultSchema=""dbo"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""true"" " +
            @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
            @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
            "<Tables>" +
            Column("Table2", 1, "id", primaryKey: true) + Column("Table2", 2, "num") +
            Column("Table1", 1, "id", primaryKey: true) + Column("Table1", 2, "id_t") + Column("Table1", 3, "num") +
            Column("Profile", 1, "Id", primaryKey: true) + Column("Profile", 2, "Table2Id") + Column("Profile", 3, "Table2Num") +
            Column("Lookup", 1, "Id", primaryKey: true) + Column("Lookup", 2, "Cc", isNullable: true) + Column("Lookup", 3, "Dd", isNullable: true) +
            Column("LookupUser", 1, "Id", primaryKey: true) + Column("LookupUser", 2, "C", isNullable: true) + Column("LookupUser", 3, "D", isNullable: true) +
            Column("Person", 1, "Id", primaryKey: true) + Column("Person", 2, "Ref", isNullable: true) +
            Column("Badge", 1, "Id", primaryKey: true) + Column("Badge", 2, "PersonRef", isNullable: true) +
            Column("Desk", 1, "Id", primaryKey: true) + Column("Desk", 2, "Code") +
            Column("Phone", 1, "Id", primaryKey: true) + Column("Phone", 2, "DeskCode") +
            "</Tables><ForeignKeys>" +
            ForeignKey("FK_Table1_Table2", "Table2", "id", "Table1", "id_t", 1) + ForeignKey("FK_Table1_Table2", "Table2", "num", "Table1", "num", 2) +
            ForeignKey("FK_Profile_Table2", "Table2", "id", "Profile", "Table2Id", 1) + ForeignKey("FK_Profile_Table2", "Table2", "num", "Profile", "Table2Num", 2) +
            ForeignKey("FK_LookupUser_Lookup", "Lookup", "Cc", "LookupUser", "C", 1) + ForeignKey("FK_LookupUser_Lookup", "Lookup", "Dd", "LookupUser", "D", 2) +
            ForeignKey("FK_Badge_Person", "Person", "Ref", "Badge", "PersonRef", 1) + ForeignKey("FK_Phone_Desk", "Desk", "Code", "Phone", "DeskCode", 1) +
            "</ForeignKeys><Indexes>" +
            Index("Table2", "PK_Table2", 1, "id", 1, true) + Index("Table2", "U_Table2", 1, "id", 2, false) + Index("Table2", "U_Table2", 2, "num", 2, false) +
            Index("Table1", "PK_Table1", 1, "id", 1, true) +
            Index("Profile", "PK_Profile", 1, "Id", 1, true) + Index("Profile", "UQ_Profile_Table2", 1, "Table2Id", 2, false) +
            Index("Profile", "UQ_Profile_Table2", 2, "Table2Num", 2, false) +
            Index("Lookup", "PK_Lookup", 1, "Id", 1, true) + Index("Lookup", "UQ_Lookup_CcDd", 1, "Cc", 2, false) + Index("Lookup", "UQ_Lookup_CcDd", 2, "Dd", 2, false) +
            Index("LookupUser", "PK_LookupUser", 1, "Id", 1, true) +
            Index("Person", "PK_Person", 1, "Id", 1, true) + Index("Person", "UQ_Person_Ref", 1, "Ref", 1, false) + Index("Badge", "PK_Badge", 1, "Id", 1, true) +
            Index("Desk", "PK_Desk", 1, "Id", 1, true) + Index("Desk", "UQ_Desk_Code", 1, "Code", 1, false) + Index("Phone", "PK_Phone", 1, "Id", 1, true) +
            "</Indexes><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
