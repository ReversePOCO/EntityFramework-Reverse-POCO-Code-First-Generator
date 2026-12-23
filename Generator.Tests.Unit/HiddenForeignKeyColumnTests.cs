using System;
using Efrpg;
using Efrpg.Templates;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;
using static Generator.Tests.Unit.PayloadXml;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     Hiding a foreign key column takes it out of the entity but leaves the navigation property. Without a mapping for that
    ///     navigation EF invents a key column of its own, such as UserId, and every query on the table fails.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class HiddenForeignKeyColumnTests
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

        private static string Generate(TemplateType templateType, params string[] hiddenColumns)
        {
            var payload = Result(
                new[]
                {
                    Column("Users", 1, "UserId", primaryKeyOrdinal: 1),
                    Column("Document", 1, "Id", primaryKeyOrdinal: 1), Column("Document", 2, "created_by"), Column("Document", 3, "reviewed_by", isNullable: true),
                    Column("Passport", 1, "Id", primaryKeyOrdinal: 1), Column("Passport", 2, "HolderId"),
                    Column("Locker", 1, "Id", primaryKeyOrdinal: 1), Column("Locker", 2, "HolderId", isNullable: true),
                    Column("Site", 1, "TenantId", primaryKeyOrdinal: 1), Column("Site", 2, "SiteNo", primaryKeyOrdinal: 2),
                    Column("Visit", 1, "Id", primaryKeyOrdinal: 1), Column("Visit", 2, "TenantId"), Column("Visit", 3, "SiteNo")
                },
                new[]
                {
                    ForeignKey("FK_Document_Author", "Document", "created_by", "Users", "UserId"),
                    ForeignKey("FK_Document_Reviewer", "Document", "reviewed_by", "Users", "UserId"),
                    ForeignKey("FK_Passport_Users", "Passport", "HolderId", "Users", "UserId"),
                    ForeignKey("FK_Locker_Users", "Locker", "HolderId", "Users", "UserId"),
                    ForeignKey("FK_Visit_Site", "Visit", "TenantId", "Site", "TenantId"), ForeignKey("FK_Visit_Site", "Visit", "SiteNo", "Site", "SiteNo", 2)
                },
                new[]
                {
                    Index("Users", "PK_Users", "UserId", true), Index("Document", "PK_Document", "Id", true),
                    Index("Passport", "PK_Passport", "Id", true), Index("Passport", "UQ_Passport_Holder", "HolderId"),
                    Index("Locker", "PK_Locker", "Id", true), Index("Locker", "UQ_Locker_Holder", "HolderId"),
                    Index("Site", "PK_Site", "TenantId", true, columnCount: 2), Index("Site", "PK_Site", "SiteNo", true, keyOrdinal: 2, columnCount: 2),
                    Index("Visit", "PK_Visit", "Id", true)
                });

            return DocSampleRunner.GenerateFromPayload(payload, () =>
            {
                Settings.TemplateType = templateType;
                var shippedUpdateColumn = Settings.UpdateColumn;
                Settings.UpdateColumn = (column, table, enumDefinitions, jsonMappings) =>
                {
                    shippedUpdateColumn(column, table, enumDefinitions, jsonMappings);
                    if (Array.IndexOf(hiddenColumns, table.DbName + "." + column.DbName) >= 0)
                        column.Hidden = true;
                };
            });
        }

        [Test]
        public void GenerateCode_EfCoreHiddenForeignKeyColumn_MapsTheRelationshipToTheRealColumn()
        {
            var generated = Generate(TemplateType.EfCore8, "Document.created_by");

            var configuration = ClassStarting(generated, "public class DocumentConfiguration");
            Assert.That(configuration, Does.Contain("builder.Property<int>(\"CreatedBy\").HasColumnName(@\"created_by\").HasColumnType(\"int\").IsRequired()"));
            Assert.That(configuration, Does.Match(@"builder\.HasOne\(a => a\.\w+\)\.WithMany\(b => b\.\w+\)\.HasForeignKey\(""CreatedBy""\).*FK_Document_Author"));
        }

        [Test]
        public void GenerateCode_EfCoreHiddenNullableForeignKeyColumn_IsAnOptionalShadowProperty()
        {
            var generated = Generate(TemplateType.EfCore8, "Document.reviewed_by");

            Assert.That(ClassStarting(generated, "public class DocumentConfiguration"), Does.Contain("builder.Property<int?>(\"ReviewedBy\").HasColumnName(@\"reviewed_by\")"));
        }

        [Test]
        public void GenerateCode_EfCoreHiddenForeignKeyColumn_IsNotAPropertyOfTheEntity()
        {
            var generated = Generate(TemplateType.EfCore8, "Document.created_by");

            Assert.That(ClassStarting(generated, "public class Document"), Does.Not.Contain("int CreatedBy"));
        }

        [Test]
        public void GenerateCode_EfCoreHiddenOneToOneForeignKeyColumn_NamesTheDependent()
        {
            var generated = Generate(TemplateType.EfCore8, "Passport.HolderId");

            Assert.That(ClassStarting(generated, "public class PassportConfiguration"), Does.Contain(".HasForeignKey<Passport>(\"HolderId\")"));
        }

        [TestCase("Visit.TenantId", "int", "TenantId")]
        [TestCase("Visit.SiteNo",   "int", "SiteNo")]
        public void GenerateCode_EfCoreCompositeForeignKeyWithOneColumnHidden_NamesEveryColumn(string hidden, string type, string shadowProperty)
        {
            var generated = Generate(TemplateType.EfCore8, hidden);

            var configuration = ClassStarting(generated, "public class VisitConfiguration");
            Assert.That(configuration, Does.Contain(".HasForeignKey(\"TenantId\", \"SiteNo\")"));
            Assert.That(configuration, Does.Contain("builder.Property<" + type + ">(\"" + shadowProperty + "\")"));
        }

        [Test]
        public void GenerateCode_Ef6HiddenForeignKeyColumn_MapsTheRelationshipToTheRealColumn()
        {
            var generated = Generate(TemplateType.Ef6, "Document.created_by");

            Assert.That(ClassStarting(generated, "public class DocumentConfiguration"), Does.Contain(".Map(c => c.MapKey(\"created_by\"))"));
        }

        [TestCase("Visit.TenantId")]
        [TestCase("Visit.SiteNo")]
        public void GenerateCode_Ef6CompositeForeignKeyWithOneColumnHidden_IsNotGenerated(string hidden)
        {
            // MapKey names columns the entity must not also have as properties, and HasForeignKey names only properties, so
            // EF6 has no mapping for a key that is half of each. One that is tried makes the whole model invalid.
            var generated = Generate(TemplateType.Ef6, hidden);

            Assert.That(generated, Does.Not.Contain("FK_Visit_Site"));
            Assert.That(ClassStarting(generated, "public class Visit"), Does.Not.Contain("Site Site"));
        }

        [Test]
        public void GenerateCode_Ef6CompositeForeignKeyWithEveryColumnHidden_MapsEveryColumn()
        {
            var generated = Generate(TemplateType.Ef6, "Visit.TenantId", "Visit.SiteNo");

            Assert.That(ClassStarting(generated, "public class VisitConfiguration"), Does.Contain(".Map(c => c.MapKey(\"TenantId\",\"SiteNo\"))"));
        }

        [TestCase("Passport", "HasRequired(a => a.User).WithOptional(b => b.Passport).Map(c => c.MapKey(\"HolderId\"))")]
        [TestCase("Locker", "HasOptional(a => a.User).WithOptionalDependent(b => b.Locker).Map(c => c.MapKey(\"HolderId\"))")]
        public void GenerateCode_Ef6HiddenOneToOneForeignKey_NamesTheColumn(string table, string expected)
        {
            // Without the column EF6 joins the two primary keys, which returns somebody else's row.
            var generated = Generate(TemplateType.Ef6, table + ".HolderId");

            Assert.That(ClassStarting(generated, "public class " + table + "Configuration"), Does.Contain(expected));
        }

        [Test]
        public void GenerateCode_NoHiddenColumns_StillUsesTheLambda()
        {
            var generated = Generate(TemplateType.EfCore8);

            Assert.That(ClassStarting(generated, "public class VisitConfiguration"), Does.Contain(".HasForeignKey(c => new { c.TenantId, c.SiteNo })"));
        }
    }
}
