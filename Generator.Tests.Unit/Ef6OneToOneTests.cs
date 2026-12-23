using Efrpg;
using Efrpg.Templates;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;
using static Generator.Tests.Unit.PayloadXml;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     EF6 maps a one-to-one by joining the primary keys of the two tables. That is right only when the foreign key is
    ///     the child's primary key: for one on another unique column it returned whichever parent shared the child's Id.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class Ef6OneToOneTests
    {
        private StaticStateSnapshot _snapshot;
        private string _ef6;
        private string _efCore;

        [OneTimeSetUp]
        public void GenerateOnce()
        {
            _snapshot = StaticStateSnapshot.Capture();
            DocSampleRunner.Pristine = _snapshot;
            _ef6 = Generate(TemplateType.Ef6);
            _efCore = Generate(TemplateType.EfCore8);
        }

        [OneTimeTearDown]
        public void RestoreStaticState()
        {
            _snapshot.Restore();
        }

        private static string Generate(TemplateType templateType)
        {
            var payload = Result(
                new[]
                {
                    Column("Users", 1, "UserId", primaryKeyOrdinal: 1),
                    Column("Passport", 1, "Id", primaryKeyOrdinal: 1), Column("Passport", 2, "HolderId"),
                    Column("Locker", 1, "Id", primaryKeyOrdinal: 1), Column("Locker", 2, "HolderId", isNullable: true),
                    Column("Photo", 1, "PhotoId", primaryKeyOrdinal: 1),
                    Column("Badge", 1, "Id", primaryKeyOrdinal: 1), Column("Badge", 2, "HolderId"),
                    Column("Avatar", 1, "AvatarId", primaryKeyOrdinal: 1),
                    Column("Ticket", 1, "Id", primaryKeyOrdinal: 1), Column("Ticket", 2, "HolderId"),
                    Column("Site", 1, "TenantId", primaryKeyOrdinal: 1), Column("Site", 2, "SiteNo", primaryKeyOrdinal: 2),
                    Column("Lease", 1, "Id", primaryKeyOrdinal: 1), Column("Lease", 2, "TenantId"), Column("Lease", 3, "SiteNo"),
                    Column("SiteNote", 1, "TenantId", primaryKeyOrdinal: 1), Column("SiteNote", 2, "SiteNo", primaryKeyOrdinal: 2),
                    Column("SiteExtra", 1, "SiteNo", primaryKeyOrdinal: 1), Column("SiteExtra", 2, "TenantId", primaryKeyOrdinal: 2)
                },
                new[]
                {
                    ForeignKey("FK_Passport", "Passport", "HolderId", "Users", "UserId"),
                    ForeignKey("FK_Locker", "Locker", "HolderId", "Users", "UserId"),
                    ForeignKey("FK_Photo", "Photo", "PhotoId", "Users", "UserId"),
                    ForeignKey("FK_Badge", "Badge", "HolderId", "Users", "UserId", isNotEnforced: true),
                    ForeignKey("FK_Avatar", "Avatar", "AvatarId", "Users", "UserId", isNotEnforced: true),
                    ForeignKey("FK_Ticket", "Ticket", "HolderId", "Users", "UserId", isNotEnforced: true),
                    ForeignKey("FK_Lease", "Lease", "TenantId", "Site", "TenantId"), ForeignKey("FK_Lease", "Lease", "SiteNo", "Site", "SiteNo", 2),
                    ForeignKey("FK_SiteNote", "SiteNote", "TenantId", "Site", "TenantId"), ForeignKey("FK_SiteNote", "SiteNote", "SiteNo", "Site", "SiteNo", 2),
                    ForeignKey("FK_SiteExtra", "SiteExtra", "TenantId", "Site", "TenantId"), ForeignKey("FK_SiteExtra", "SiteExtra", "SiteNo", "Site", "SiteNo", 2)
                },
                new[]
                {
                    Index("Users", "PK_Users", "UserId", true),
                    Index("Passport", "PK_Passport", "Id", true), Index("Passport", "UQ_Passport", "HolderId"),
                    Index("Locker", "PK_Locker", "Id", true), Index("Locker", "UQ_Locker", "HolderId"),
                    Index("Photo", "PK_Photo", "PhotoId", true),
                    Index("Badge", "PK_Badge", "Id", true), Index("Badge", "UQ_Badge", "HolderId"),
                    Index("Avatar", "PK_Avatar", "AvatarId", true),
                    Index("Ticket", "PK_Ticket", "Id", true),
                    Index("Site", "PK_Site", "TenantId", true, columnCount: 2), Index("Site", "PK_Site", "SiteNo", true, keyOrdinal: 2, columnCount: 2),
                    Index("Lease", "PK_Lease", "Id", true),
                    Index("Lease", "UQ_Lease", "TenantId", columnCount: 2), Index("Lease", "UQ_Lease", "SiteNo", keyOrdinal: 2, columnCount: 2),
                    Index("SiteNote", "PK_SiteNote", "TenantId", true, columnCount: 2), Index("SiteNote", "PK_SiteNote", "SiteNo", true, keyOrdinal: 2, columnCount: 2),
                    Index("SiteExtra", "PK_SiteExtra", "SiteNo", true, columnCount: 2), Index("SiteExtra", "PK_SiteExtra", "TenantId", true, keyOrdinal: 2, columnCount: 2)
                });

            return DocSampleRunner.GenerateFromPayload(payload, () => Settings.TemplateType = templateType);
        }

        [TestCase("Passport",  "HasRequired(a => a.User).WithMany(b => b.Passports).HasForeignKey(c => c.HolderId)")]
        [TestCase("Locker",    "HasOptional(a => a.User).WithMany(b => b.Lockers).HasForeignKey(c => c.HolderId)")]
        [TestCase("Lease",     "HasRequired(a => a.Site).WithMany(b => b.Leases).HasForeignKey(c => new { c.TenantId, c.SiteNo })")]
        public void GenerateCode_Ef6UniqueForeignKeyThatIsNotThePrimaryKey_NamesTheForeignKey(string table, string expected)
        {
            Assert.That(ClassStarting(_ef6, "public class " + table + "Configuration"), Does.Contain(expected));
        }

        [Test]
        public void GenerateCode_Ef6UniqueForeignKeyThatIsNotThePrimaryKey_GivesTheParentACollection()
        {
            Assert.That(ClassStarting(_ef6, "public class User"), Does.Contain("ICollection<Passport> Passports { get; set; }"));
        }

        [Test]
        public void GenerateCode_Ef6SharedPrimaryKeyInADifferentOrder_IsNotGenerated()
        {
            // SiteExtra's key is SiteNo, TenantId and its parent's TenantId, SiteNo. As a one-to-one EF6 pairs them in that
            // order, and it rejects the whole model when a foreign key that is the primary key is many-to-one.
            Assert.That(_ef6, Does.Not.Contain("FK_SiteExtra"));
            Assert.That(ClassStarting(_ef6, "public class SiteExtra"), Does.Not.Contain("Site Site"));
        }

        [TestCase("Photo",    "HasRequired(a => a.User).WithOptional(b => b.Photo)")]
        [TestCase("SiteNote", "HasRequired(a => a.Site).WithOptional(b => b.SiteNote)")]
        public void GenerateCode_Ef6ForeignKeyThatIsThePrimaryKey_IsOneToOne(string table, string expected)
        {
            Assert.That(ClassStarting(_ef6, "public class " + table + "Configuration"), Does.Contain(expected));
        }

        [TestCase("Badge",  "HasRequired(a => a.User).WithMany(b => b.Badges).HasForeignKey(c => c.HolderId)")]
        [TestCase("Ticket", "HasRequired(a => a.User).WithMany(b => b.Tickets).HasForeignKey(c => c.HolderId)")]
        [TestCase("Avatar", "HasRequired(a => a.User).WithOptional(b => b.Avatar)")]
        public void GenerateCode_Ef6DisabledForeignKeyThatCannotBeNull_IsRequired(string table, string expected)
        {
            // EF6 rejects the whole model when the foreign key of an optional relationship is a property that cannot be null.
            Assert.That(ClassStarting(_ef6, "public class " + table + "Configuration"), Does.Contain(expected));
        }

        [Test]
        public void GenerateCode_EfCoreUniqueForeignKeyThatIsNotThePrimaryKey_IsStillOneToOne()
        {
            Assert.That(ClassStarting(_efCore, "public class PassportConfiguration"), Does.Contain(".WithOne(b => b.Passport).HasForeignKey<Passport>(c => c.HolderId)"));
        }
    }
}
