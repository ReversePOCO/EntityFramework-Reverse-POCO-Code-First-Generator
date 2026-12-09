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
        private bool _includeTemporalHistoryTables;

        [SetUp]
        public void SetUp()
        {
            _templateType                 = Settings.TemplateType;
            _databaseType                 = Settings.DatabaseType;
            _elementsToGenerate           = Settings.ElementsToGenerate;
            _includeTemporalHistoryTables = Settings.IncludeTemporalHistoryTables;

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
            Settings.IncludeTemporalHistoryTables = _includeTemporalHistoryTables;
        }

        [Test]
        public void Read_TemporalTablesSection_IsParsed()
        {
            var result = EfrpgResultXmlReader.Read(
                "<EfrpgResult schemaVersion=\"" + EfrpgResultXmlReader.RequiredSchemaVersion + "\"><TemporalTables>" +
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
            var (filter, context) = Generate();

            Assert.That(filter.Tables.Select(t => t.DbName), Is.EquivalentTo(new[] { "TemporalDepartment" }));
            StringAssert.Contains("modelBuilder.Entity<TemporalDepartment>().ToTable(tb => tb.IsTemporal(ttb =>", context);
            StringAssert.Contains("ttb.UseHistoryTable(\"TemporalDepartmentHistory\", \"dbo\");", context);
            StringAssert.Contains("ttb.HasPeriodStart(\"SysStartTime\").HasColumnName(\"SysStartTime\");", context);
            StringAssert.Contains("ttb.HasPeriodEnd(\"SysEndTime\").HasColumnName(\"SysEndTime\");", context);
        }

        [Test]
        public void IncludeTemporalHistoryTables_HistoryTableIsGenerated()
        {
            Settings.IncludeTemporalHistoryTables = true;

            var (filter, context) = Generate();

            Assert.That(filter.Tables.Select(t => t.DbName), Is.EquivalentTo(new[] { "TemporalDepartment", "TemporalDepartmentHistory" }));
            StringAssert.Contains("tb.IsTemporal(", context);
        }

        [Test]
        public void NonSqlServer_TemporalTableIsNotMappedAndHistoryTableIsGenerated()
        {
            Settings.DatabaseType = DatabaseType.PostgreSQL;

            var (filter, context) = Generate();

            Assert.That(filter.Tables.Select(t => t.DbName), Is.EquivalentTo(new[] { "TemporalDepartment", "TemporalDepartmentHistory" }));
            StringAssert.DoesNotContain("IsTemporal", context);
        }

        private static (IDbContextFilter filter, string context) Generate()
        {
            var result = FakeDatabaseReader.CreateResult();
            result.DefaultSchema = "dbo";
            foreach (var table in new[] { "TemporalDepartment", "TemporalDepartmentHistory" })
            {
                var isTemporal = table == "TemporalDepartment";
                result.Tables.Add(Column(table, 1, "DeptID", "int", isTemporal, 0));
                result.Tables.Add(Column(table, 2, "SysStartTime", "datetime2", false, isTemporal ? (byte) 1 : (byte) 0));
                result.Tables.Add(Column(table, 3, "SysEndTime", "datetime2", false, isTemporal ? (byte) 2 : (byte) 0));
            }
            result.TemporalTables.Add(new RawTemporalTable("dbo", "TemporalDepartment", "dbo", "TemporalDepartmentHistory", "SysStartTime", "SysEndTime"));

            var generator = new GeneratorEfCore(new FileManagementService(new GeneratedTextTransformation()));
            generator.Init(result, string.Empty);
            generator.LoadTables();

            var filter = generator.FilterList.GetFilters().Single().Value;
            var output = new CodeGenerator(generator, filter).GenerateContext();

            return (filter, string.Join(Environment.NewLine, output.Code));
        }

        private static RawTable Column(string tableName, int ordinal, string columnName, string typeName, bool primaryKey, byte generatedAlwaysType)
        {
            return new RawTable("dbo", tableName, false, false, 0, typeName, false, 0, 7, 0, false, false, false,
                generatedAlwaysType, false, primaryKey ? 1 : 0, primaryKey, false, null, ordinal, columnName, null);
        }
    }
}
