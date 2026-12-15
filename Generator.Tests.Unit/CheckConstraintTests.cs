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
    ///     #908. With Settings.GenerateCheckConstraints on, each CHECK constraint the efrpg tool reports (wire schema
    ///     version 5) is mapped with HasCheckConstraint on the table builder, so a migration or EnsureCreated recreates it.
    ///     It is off by default, and EF6 has no equivalent.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    [Category(Constants.CI)]
    public class CheckConstraintTests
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
        public void Read_CheckConstraintsSection_IsParsed()
        {
            var result = EfrpgResultXmlReader.Read(Payload);

            var check = result.CheckConstraints.Single(x => x.ConstraintName == "CK_FulfilmentOrder_Quantity");
            Assert.That(new[] { check.SchemaName, check.TableName, check.Definition }, Is.EqualTo(new[] { "dbo", "FulfilmentOrder", "([Quantity]>(0))" }));
        }

        [Test]
        public void Read_ToolBeforeSchemaVersion5_ReadsAsNoCheckConstraints()
        {
            var result = EfrpgResultXmlReader.Read("<EfrpgResult schemaVersion=\"" + EfrpgResultXmlReader.RequiredSchemaVersion + "\" />");

            Assert.That(result.CheckConstraints, Is.Empty);
        }

        [Test]
        public void GenerateCode_SettingOffByDefault_HasNoCheckConstraints()
        {
            var generated = DocSampleRunner.GenerateFromPayload(Payload, () => Settings.DatabaseType = DatabaseType.SqlServer);

            Assert.That(generated, Does.Not.Contain("HasCheckConstraint"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GenerateCode_SettingOn_MapsEachConstraintOnTheTableBuilder(bool useDataAnnotations)
        {
            var configuration = Configuration(TemplateType.EfCore8, useDataAnnotations);

            Assert.That(configuration, Does.Contain(@"builder.ToTable(tb => tb.HasCheckConstraint(""CK_FulfilmentOrder_Quantity"", @""([Quantity]>(0))""));"));
            Assert.That(configuration, Does.Contain(@"builder.ToTable(tb => tb.HasCheckConstraint(""CK_FulfilmentOrder_State"", @""([State]='SHIPPED' OR [State]='NEW')""));"));
        }

        [Test]
        public void GenerateCode_DoubleQuoteInTheExpression_IsDoubledInTheVerbatimString()
        {
            var configuration = Configuration(TemplateType.EfCore8);

            Assert.That(configuration, Does.Contain(@"tb.HasCheckConstraint(""CK_FulfilmentOrder_Quoted"", @""(""""Note"""" <> '')"")"));
        }

        [Test]
        public void GenerateCode_UnnamedConstraint_IsNamedAfterItsTable()
        {
            var configuration = Configuration(TemplateType.EfCore8);

            Assert.That(configuration, Does.Contain(@"tb.HasCheckConstraint(""CK_FulfilmentOrder_1"", @""CustomerId > 0"")"));
        }

        [Test]
        public void GenerateCode_SettingOn_ConstraintsAreInNameOrder()
        {
            var configuration = Configuration(TemplateType.EfCore10);

            var names = Regex.Matches(configuration, @"HasCheckConstraint\(""([^""]+)""").Cast<Match>().Select(m => m.Groups[1].Value);
            Assert.That(names, Is.EqualTo(new[] { "CK_FulfilmentOrder_1", "CK_FulfilmentOrder_Quantity", "CK_FulfilmentOrder_Quoted", "CK_FulfilmentOrder_State" }));
        }

        [Test]
        public void GenerateCode_Ef6_HasNoCheckConstraints()
        {
            var generated = DocSampleRunner.GenerateFromPayload(Payload, () =>
            {
                Settings.DatabaseType = DatabaseType.SqlServer;
                Settings.TemplateType = TemplateType.Ef6;
                Settings.GenerateCheckConstraints = true;
            });

            Assert.That(generated, Does.Not.Contain("CheckConstraint"));
        }

        private static string Configuration(TemplateType templateType, bool useDataAnnotations = false)
        {
            var generated = DocSampleRunner.GenerateFromPayload(Payload, () =>
            {
                Settings.DatabaseType = DatabaseType.SqlServer;
                Settings.TemplateType = templateType;
                Settings.UseDataAnnotations = useDataAnnotations;
                Settings.GenerateCheckConstraints = true;
            });

            var match = Regex.Match(generated, @"public class FulfilmentOrderConfiguration.*?\n}\n", RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, "FulfilmentOrderConfiguration was not generated");
            return match.Value;
        }

        private static string Column(int ordinal, string name, string typeName, bool primaryKey = false)
        {
            return $@"<Row schemaName=""dbo"" tableName=""FulfilmentOrder"" isView=""false"" isSynonym=""false"" ordinal=""{ordinal}"" columnName=""{name}"" typeName=""{typeName}"" " +
                   $@"isNullable=""false"" maxLength=""10"" precision=""0"" scale=""0"" dateTimePrecision=""0"" isIdentity=""false"" isComputed=""false"" " +
                   $@"isRowGuid=""false"" generatedAlwaysType=""0"" isStoreGenerated=""false"" primaryKey=""{(primaryKey ? "true" : "false")}"" primaryKeyOrdinal=""{(primaryKey ? 1 : 0)}"" " +
                   @"isForeignKey=""false"" synonymTriggerName="""" default="""" />";
        }

        private static string Check(string name, string definition)
        {
            return $@"<Row schemaName=""dbo"" tableName=""FulfilmentOrder"" constraintName=""{name}"" definition=""{definition}"" />";
        }

        private static readonly string Payload =
            @"<EfrpgResult schemaVersion=""5"" toolVersion=""1.5.0"" defaultSchema=""dbo"" databaseDetails="""" includeSchema=""true"" canReadStoredProcedures=""false"" " +
            @"hasIdentityColumnSupport=""true"" doNotSpecifySizeForMaxLength=""false"">" +
            @"<Licence status=""Valid"" file="""" registeredTo="""" company="""" licenceType=""Commercial"" numLicences=""1"" validUntil=""31 DEC 9999"" />" +
            "<Tables>" +
            Column(1, "Id", "int", primaryKey: true) + Column(2, "CustomerId", "int") + Column(3, "State", "varchar") + Column(4, "Quantity", "int") + Column(5, "Note", "varchar") +
            "</Tables><ForeignKeys /><Indexes /><ExtendedProperties /><Sequences /><Triggers /><MemoryOptimisedTables /><TemporalTables />" +
            "<CheckConstraints>" +
            Check("CK_FulfilmentOrder_State", "([State]='SHIPPED' OR [State]='NEW')") +
            Check("CK_FulfilmentOrder_Quantity", "([Quantity]&gt;(0))") +
            Check("CK_FulfilmentOrder_Quoted", "(&quot;Note&quot; &lt;&gt; '')") +
            Check("", "CustomerId &gt; 0") +
            "</CheckConstraints><StoredProcedures /><Errors /></EfrpgResult>";
    }
}
