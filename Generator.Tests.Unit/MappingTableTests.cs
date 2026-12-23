using System.Xml.Linq;
using Efrpg;
using Efrpg.Templates;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;
using static Generator.Tests.Unit.PayloadXml;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     A table that only joins two others becomes a many-to-many relationship when Settings.UseMappingTables is on. It joins
    ///     two others only if each of its two columns has a foreign key of its own.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class MappingTableTests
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

        private static readonly XElement[] StudentsAndCourses =
        {
            Column("Student", 1, "StudentId", primaryKeyOrdinal: 1), Column("Course", 1, "CourseId", primaryKeyOrdinal: 1),
            Column("Enrolment", 1, "StudentId", primaryKeyOrdinal: 1), Column("Enrolment", 2, "CourseId", primaryKeyOrdinal: 2)
        };

        private static string Generate(string payload, string tableSuffix = null)
        {
            return DocSampleRunner.GenerateFromPayload(payload, () =>
            {
                Settings.TemplateType = TemplateType.EfCore8;
                Settings.UseMappingTables = true;
                Settings.TableSuffix = tableSuffix;
            });
        }

        [Test]
        public void GenerateCode_OneForeignKeyOverBothColumns_IsNotAMappingTable()
        {
            var payload = Result(
                new[]
                {
                    Column("OrderLine", 1, "OrderId", primaryKeyOrdinal: 1), Column("OrderLine", 2, "LineNo", primaryKeyOrdinal: 2), Column("OrderLine", 3, "Quantity"),
                    Column("BackOrder", 1, "OrderId", primaryKeyOrdinal: 1), Column("BackOrder", 2, "LineNo", primaryKeyOrdinal: 2)
                },
                new[] { ForeignKey("FK_BackOrder_OrderLine", "BackOrder", "OrderId", "OrderLine", "OrderId"), ForeignKey("FK_BackOrder_OrderLine", "BackOrder", "LineNo", "OrderLine", "LineNo", 2) });

            var generated = Generate(payload);

            Assert.That(generated, Does.Not.Contain("UsingEntity"));
            Assert.That(ClassStarting(generated, "public class BackOrderConfiguration"), Does.Contain(".HasForeignKey<BackOrder>(c => new { c.OrderId, c.LineNo })"));
        }

        [Test]
        public void GenerateCode_TwoForeignKeysOnOneColumn_StillPairsTheTwoColumns()
        {
            var payload = Result(StudentsAndCourses, new[]
            {
                ForeignKey("FK_1", "Enrolment", "StudentId", "Student", "StudentId"),
                ForeignKey("FK_2_Duplicate", "Enrolment", "StudentId", "Student", "StudentId"),
                ForeignKey("FK_3", "Enrolment", "CourseId", "Course", "CourseId")
            });

            var generated = Generate(payload);

            Assert.That(generated, Does.Contain("HasForeignKey(\"CourseId\")").And.Contain("HasForeignKey(\"StudentId\")"));
        }

        [Test]
        public void GenerateCode_MappingTableWithATableSuffix_UsesTheClassNames()
        {
            var payload = Result(StudentsAndCourses,
                new[] { ForeignKey("FK_1", "Enrolment", "StudentId", "Student", "StudentId"), ForeignKey("FK_2", "Enrolment", "CourseId", "Course", "CourseId") });

            var generated = Generate(payload, "Entity");

            Assert.That(generated, Does.Contain("HasMany<CourseEntity>(").And.Contain("j.HasOne<CourseEntity>()").And.Contain("j.HasOne<StudentEntity>()"));
        }
    }
}
