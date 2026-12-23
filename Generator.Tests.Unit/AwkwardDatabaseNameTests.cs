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
    ///     A quoted identifier can hold any character, so a name can contain a double quote or a backslash, which a C# string
    ///     literal has to escape, or nothing at all that a C# identifier may contain.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class AwkwardDatabaseNameTests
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

        private static string Generate(TemplateType templateType, bool useDataAnnotations = false)
        {
            var payload = Result(
                new[]
                {
                    Column("Pipe \"steel\"", 1, "Id", primaryKeyOrdinal: 1), Column("Pipe \"steel\"", 2, "Size \"in\""), Column("Pipe \"steel\"", 3, "Bend\\Angle"),
                    Column("Fitting", 1, "Id", primaryKeyOrdinal: 1), Column("Fitting", 2, "PipeId")
                },
                new[] { ForeignKey("FK \"pipe\"", "Fitting", "PipeId", "Pipe \"steel\"", "Id") },
                new[]
                {
                    Index("Pipe \"steel\"", "PK \"pipe\"", "Id", true), Index("Pipe \"steel\"", "IX a\\b", "Size \"in\"", isUnique: false),
                    Index("Fitting", "PK_Fitting", "Id", true)
                });

            return DocSampleRunner.GenerateFromPayload(payload, () =>
            {
                Settings.TemplateType = templateType;
                Settings.UseDataAnnotations = useDataAnnotations;
            });
        }

        [TestCase(TemplateType.EfCore8)]
        [TestCase(TemplateType.Ef6)]
        public void GenerateCode_ColumnNameWithADoubleQuote_IsEscaped(TemplateType templateType)
        {
            var generated = Generate(templateType);

            Assert.That(generated, Does.Contain(".HasColumnName(@\"Size \"\"in\"\"\")"));
        }

        [TestCase(TemplateType.EfCore8)]
        [TestCase(TemplateType.Ef6)]
        public void GenerateCode_TableNameWithADoubleQuote_IsEscaped(TemplateType templateType)
        {
            var generated = Generate(templateType);

            Assert.That(generated, Does.Contain("ToTable(\"Pipe \\\"steel\\\"\""));
        }

        [Test]
        public void GenerateCode_TableAttributeWithADoubleQuote_IsEscaped()
        {
            var generated = Generate(TemplateType.EfCore8, true);

            Assert.That(generated, Does.Contain("[Table(\"Pipe \\\"steel\\\"\", Schema = \"dbo\")]"));
        }

        [TestCase(".HasName(\"PK \\\"pipe\\\"\")")]
        [TestCase("\"IX a\\\\b\")")]
        [TestCase(".HasConstraintName(\"FK \\\"pipe\\\"\")")]
        public void GenerateCode_KeyIndexAndConstraintNames_AreEscaped(string expected)
        {
            var generated = Generate(TemplateType.EfCore8);

            Assert.That(generated, Does.Contain(expected));
        }

        // Everything else in a payload that has a name of its own, on a table that is a temporal table with a trigger.
        private static string GenerateOtherObjects(TemplateType templateType)
        {
            var payload = Result(new[]
                {
                    Column("Pipe", 1, "Id", primaryKeyOrdinal: 1), Column("Pipe", 2, "Valid \"from\"", "datetime2"), Column("Pipe", 3, "Valid \"to\"", "datetime2")
                }, null, null,
                new XElement("Sequences", new XElement("Row", new XAttribute("schema", "dbo"), new XAttribute("name", "Seq \"a\""), new XAttribute("dataType", "int"),
                    new XAttribute("startValue", "1"), new XAttribute("incrementValue", "1"), new XAttribute("minValue", "1"), new XAttribute("maxValue", "9"),
                    new XAttribute("isCycleEnabled", "false"),
                    new XElement("TableMappings", new XElement("Row", new XAttribute("tableSchema", "dbo"), new XAttribute("tableName", "Pipe"))))),
                new XElement("Triggers", new XElement("Row", new XAttribute("schemaName", "dbo"), new XAttribute("tableName", "Pipe"), new XAttribute("triggerName", "TR \"a\""))),
                new XElement("TemporalTables", new XElement("Row", new XAttribute("schemaName", "dbo"), new XAttribute("tableName", "Pipe"),
                    new XAttribute("historySchemaName", "dbo"), new XAttribute("historyTableName", "Pipe \"old\""),
                    new XAttribute("periodStartColumn", "Valid \"from\""), new XAttribute("periodEndColumn", "Valid \"to\""))),
                new XElement("StoredProcedures", Routine("Get \"big\" pipes", "Size \"in\"")));

            return DocSampleRunner.GenerateFromPayload(payload, () => Settings.TemplateType = templateType);
        }

        private static XElement Routine(string name, string returnColumn)
        {
            return new XElement("Row", new XAttribute("schema", "dbo"), new XAttribute("name", name), new XAttribute("isTableValuedFunction", "false"),
                new XAttribute("isScalarValuedFunction", "false"), new XAttribute("isStoredProcedure", "true"), new XAttribute("returnModelsRead", "true"),
                new XAttribute("returnModelError", ""),
                new XElement("ReturnModels", new XElement("ResultSet", new XAttribute("index", 0),
                    new XElement("Column", new XAttribute("columnName", returnColumn), new XAttribute("dataTypeFullName", "System.Int32"), new XAttribute("dataTypeName", "Int32"),
                        new XAttribute("dataTypeNamespace", "System"), new XAttribute("dataTypeAssemblyQualifiedName", "System.Int32, mscorlib"),
                        new XAttribute("allowDBNull", "false"), new XAttribute("unique", "false"), new XAttribute("precision", 10), new XAttribute("scale", 0)))));
        }

        [TestCase("HasSequence<int>(\"Seq \\\"a\\\"\", \"dbo\")")]
        [TestCase("HasTrigger(\"TR \\\"a\\\"\")")]
        [TestCase("UseHistoryTable(\"Pipe \\\"old\\\"\", \"dbo\")")]
        [TestCase("HasPeriodStart(\"Valid \\\"from\\\"\").HasColumnName(\"Valid \\\"from\\\"\")")]
        [TestCase("HasPeriodEnd(\"Valid \\\"to\\\"\").HasColumnName(\"Valid \\\"to\\\"\")")]
        [TestCase("[dbo].[Get \\\"big\\\" pipes]")]
        [TestCase(".HasColumnName(\"Size \\\"in\\\"\")")]
        public void GenerateCode_EfCoreNamesOfOtherObjects_AreEscaped(string expected)
        {
            var generated = GenerateOtherObjects(TemplateType.EfCore8);

            Assert.That(generated, Does.Contain(expected));
        }

        [Test]
        public void GenerateCode_Ef6ProcedureNameWithADoubleQuote_IsEscaped()
        {
            var generated = GenerateOtherObjects(TemplateType.Ef6);

            Assert.That(generated, Does.Contain("[dbo].[Get \\\"big\\\" pipes]"));
        }

        [TestCase("new IndexAttribute(\"IX a\\\\b\", 1)")]
        public void GenerateCode_Ef6IndexName_IsEscaped(string expected)
        {
            var generated = Generate(TemplateType.Ef6);

            Assert.That(generated, Does.Contain(expected));
        }

        [Test]
        public void GenerateCode_ColumnNameThatIsOnlyAnEmoji_KeepsTheModel()
        {
            var payload = Result(new[] { Column("T", 1, "Id", primaryKeyOrdinal: 1), Column("T", 2, "\U0001F600") });

            var generated = DocSampleRunner.GenerateFromPayload(payload, () => { });

            Assert.That(generated, Does.Not.Contain("Failed to read database schema"));
            Assert.That(ClassStarting(generated, "public class TConfiguration"), Does.Contain(".HasColumnName(@\"\U0001F600\")"));
        }

        [Test]
        public void CleanUp_NameWithNothingAnIdentifierCanHold_IsStillAnIdentifier()
        {
            var name = NamingHelper.CleanUp("\U0001F600");

            Assert.That(name, Does.Match("^C[0-9]+$"));
        }
    }
}
