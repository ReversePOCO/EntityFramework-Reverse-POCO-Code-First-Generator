namespace Generator.Tests.Unit
{
    using Common;
    using Efrpg;
    using Efrpg.FileManagement;
    using Efrpg.Filtering;
    using Efrpg.Generators;
    using Efrpg.Readers;
    using Efrpg.Templates;
    using NUnit.Framework;
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    ///     SQL Server system-versioned temporal tables are mapped with IsTemporal(), and their history tables are left
    ///     to EF Core rather than generated as entities of their own.
    /// </summary>
    [TestFixture, NonParallelizable]
    [Category(Constants.CI)]
    public class TemporalTableTests
    {
        private TemplateType _templateType;
        private DatabaseType _databaseType;
        private Elements _elementsToGenerate;
        private bool _useTemporalTables;

        [SetUp]
        public void SetUp()
        {
            _templateType                 = Settings.TemplateType;
            _databaseType                 = Settings.DatabaseType;
            _elementsToGenerate           = Settings.ElementsToGenerate;
            _useTemporalTables            = Settings.UseTemporalTables;

            Settings.TemplateType       = TemplateType.EfCore8;
            Settings.DatabaseType       = DatabaseType.SqlServer;
            Settings.ElementsToGenerate = Elements.Poco | Elements.Context | Elements.PocoConfiguration;

            FilterSettings.Reset();
            FilterSettings.AddDefaults();
            FilterSettings.CheckSettings();
        }

        [TearDown]
        public void TearDown()
        {
            // Settings is static, so anything set here leaks into whichever test runs next unless it is put back.
            Settings.TemplateType                 = _templateType;
            Settings.DatabaseType                 = _databaseType;
            Settings.ElementsToGenerate           = _elementsToGenerate;
            Settings.UseTemporalTables            = _useTemporalTables;
        }

        [Test]
        public void Read_TemporalTablesSection_IsParsed()
        {
            var result = EfrpgResultXmlReader.Read(
                "<EfrpgResult schemaVersion=\"4\"><TemporalTables>" +
                "<Row schemaName=\"dbo\" tableName=\"TemporalDepartment\" historySchemaName=\"hist\" historyTableName=\"TemporalDepartmentHistory\" periodStartColumn=\"SysStartTime\" periodEndColumn=\"SysEndTime\" />" +
                "</TemporalTables></EfrpgResult>");

            var temporal = result.TemporalTables.Single();
            Assert.Multiple(() =>
            {
                Assert.That(temporal.SchemaName,        Is.EqualTo("dbo"));
                Assert.That(temporal.TableName,         Is.EqualTo("TemporalDepartment"));
                Assert.That(temporal.HistorySchemaName, Is.EqualTo("hist"));
                Assert.That(temporal.HistoryTableName,  Is.EqualTo("TemporalDepartmentHistory"));
                Assert.That(temporal.PeriodStartColumn, Is.EqualTo("SysStartTime"));
                Assert.That(temporal.PeriodEndColumn,   Is.EqualTo("SysEndTime"));
            });
        }

        [Test]
        public void Read_ToolWithoutTemporalSupport_ReadsAsNoTemporalTables()
        {
            var result = EfrpgResultXmlReader.Read("<EfrpgResult schemaVersion=\"" + EfrpgResultXmlReader.RequiredSchemaVersion + "\" />");

            Assert.That(result.TemporalTables, Is.Empty);
        }

        [Test]
        public void SqlServerEfCore_TemporalTable_IsMappedAndHistoryTableIsNotGenerated()
        {
            var (filter, context, poco, configuration) = Generate(includeCaseVariant: true);

            Assert.That(filter.Tables.Select(t => t.Schema.DbName + "." + t.DbName), Is.EquivalentTo(new[] { "dbo.TemporalDepartment", "dbo.temporaldepartmenthistory" }));
            StringAssert.DoesNotContain("IsTemporal", context);
            StringAssert.Contains("builder.ToTable(tb => tb.IsTemporal(ttb =>", configuration);
            StringAssert.Contains("ttb.UseHistoryTable(\"TemporalDepartmentHistory\", \"dbo\");", configuration);
            StringAssert.Contains("ttb.HasPeriodStart(\"SysStartTime\").HasColumnName(\"SysStartTime\").HasPrecision(3);", configuration);
            StringAssert.Contains("ttb.HasPeriodEnd(\"SysEndTime\").HasColumnName(\"SysEndTime\").HasPrecision(2);", configuration);
            StringAssert.DoesNotContain("SysStartTime", poco);
            StringAssert.DoesNotContain("SysEndTime", poco);
            StringAssert.DoesNotContain("builder.Property(x => x.SysStartTime)", configuration);
            StringAssert.DoesNotContain("builder.Property(x => x.SysEndTime)", configuration);
        }

        [Test]
        public void ConfigurationOnly_TemporalMappingIsGenerated()
        {
            Settings.ElementsToGenerate = Elements.Poco | Elements.PocoConfiguration;

            var (filter, context, _, configuration) = Generate();

            Assert.That(context, Is.Empty);
            StringAssert.Contains("builder.ToTable(tb => tb.IsTemporal(ttb =>", configuration);
            StringAssert.Contains("ttb.HasPeriodStart(\"SysStartTime\").HasColumnName(\"SysStartTime\").HasPrecision(3);", configuration);
        }

        [Test]
        public void NonSqlServer_TemporalTableIsNotMappedAndHistoryTableIsGenerated()
        {
            Settings.DatabaseType = DatabaseType.PostgreSQL;

            var (filter, context, poco, _) = Generate();

            Assert.That(filter.Tables.Select(t => t.DbName), Is.EquivalentTo(new[] { "TemporalDepartment", "TemporalDepartmentHistory" }));
            StringAssert.DoesNotContain("IsTemporal", context);
            StringAssert.Contains("SysStartTime", poco);
            StringAssert.Contains("SysEndTime", poco);
        }

        [Test]
        public void Ef6_TemporalTableIsNotMappedAndHistoryTableIsGenerated()
        {
            Settings.TemplateType = TemplateType.Ef6;

            var (filter, context, poco, _) = Generate(true);

            Assert.That(filter.Tables.Select(t => t.DbName), Is.EquivalentTo(new[] { "TemporalDepartment", "TemporalDepartmentHistory" }));
            StringAssert.DoesNotContain("IsTemporal", context);
            StringAssert.Contains("SysStartTime", poco);
            StringAssert.Contains("SysEndTime", poco);
        }

        [Test]
        public void UseTemporalTablesOff_TemporalTableIsNotMappedAndHistoryTableIsGenerated()
        {
            Settings.UseTemporalTables = false;

            var (filter, context, poco, configuration) = Generate();

            Assert.That(filter.Tables.Select(t => t.DbName), Is.EquivalentTo(new[] { "TemporalDepartment", "TemporalDepartmentHistory" }));
            StringAssert.DoesNotContain("IsTemporal", configuration);
            StringAssert.Contains("SysStartTime", poco);
            StringAssert.Contains("SysEndTime", poco);
        }

        [Test]
        public void ToolWithoutTemporalSupport_TemporalTableIsNotMappedAndHistoryTableIsGenerated()
        {
            var (filter, context, poco, _) = Generate(includeTemporalMetadata: false);

            Assert.That(filter.Tables.Select(t => t.DbName), Is.EquivalentTo(new[] { "TemporalDepartment", "TemporalDepartmentHistory" }));
            StringAssert.DoesNotContain("IsTemporal", context);
            StringAssert.Contains("SysStartTime", poco);
            StringAssert.Contains("SysEndTime", poco);
        }

        private static (IDbContextFilter filter, string context, string poco, string configuration) Generate(bool ef6 = false, bool includeTemporalMetadata = true, bool includeCaseVariant = false)
        {
            var result = FakeDatabaseReader.CreateResult();
            result.DefaultSchema = "dbo";
            foreach (var table in new[] { "TemporalDepartment", "TemporalDepartmentHistory" })
            {
                var isTemporal = table == "TemporalDepartment";
                result.Tables.Add(Column(table, 1, "DeptID", "int", isTemporal, 0));
                result.Tables.Add(Column(table, 2, "SysStartTime", "datetime2", false, isTemporal ? (byte) 1 : (byte) 0, 3));
                result.Tables.Add(Column(table, 3, "SysEndTime", "datetime2", false, isTemporal ? (byte) 2 : (byte) 0, 2));
            }
            if (includeCaseVariant)
                result.Tables.Add(Column("temporaldepartmenthistory", 1, "Id", "int", true, 0));
            if (includeTemporalMetadata)
                result.TemporalTables.Add(new RawTemporalTable("dbo", "TemporalDepartment", "dbo", "TemporalDepartmentHistory", "SysStartTime", "SysEndTime"));

            var fileManagement = new FileManagementService(new GeneratedTextTransformation());
            Efrpg.Generators.Generator generator = ef6 ? (Efrpg.Generators.Generator) new GeneratorEf6(fileManagement) : new GeneratorEfCore(fileManagement);
            generator.Init(result, string.Empty);
            generator.LoadTables();

            var filter = generator.FilterList.GetFilters().Single().Value;
            var codeGenerator = new CodeGenerator(generator, filter);
            var tableToGenerate = filter.Tables.Single(t => t.DbName == "TemporalDepartment");
            var contextOutput = codeGenerator.GenerateContext();
            return (filter,
                contextOutput == null ? string.Empty : string.Join(Environment.NewLine, contextOutput.Code),
                string.Join(Environment.NewLine, codeGenerator.GeneratePoco(tableToGenerate).Code),
                string.Join(Environment.NewLine, codeGenerator.GeneratePocoConfiguration(tableToGenerate).Code));
        }

        private static RawTable Column(string tableName, int ordinal, string columnName, string typeName, bool primaryKey, byte generatedAlwaysType, int dateTimePrecision = 7, string schemaName = "dbo")
        {
            return new RawTable(schemaName, tableName, false, false, 0, typeName, false, 0, dateTimePrecision, 0, false, false, false,
                generatedAlwaysType, false, primaryKey ? 1 : 0, primaryKey, false, null, ordinal, columnName, null);
        }
    }
}
