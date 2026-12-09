using System;
using System.IO;
using Efrpg;
using Efrpg.Templates;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     A procedure whose result set cannot be discovered gets its error written as a comment above the method.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class StoredProcReturnModelErrorTests
    {
        private const string FlattenedComment =
            "// Unable to determine return model for 'BbRegenBilling'. Error: Invalid object name '#site'. Invalid object name '#TT'.";

        /// <summary>
        ///     What efrpg 1.3.1 sends when discovery fails on more than one statement: SQL Server reports each failure on
        ///     its own line, and the tool passes the message on unchanged.
        /// </summary>
        private const string RegenBillingDiscoveryFailedTwice =
            @"<Row schema=""dbo"" name=""bb_regen_billing"" isTableValuedFunction=""false"" isScalarValuedFunction=""false"" isStoredProcedure=""true"" returnModelsRead=""true"" returnModelError=""Invalid object name '#site'.&#xD;&#xA;Invalid object name '#TT'."" />";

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
        public void GenerateCode_MultiLineReturnModelError_KeepsTheWholeErrorInsideTheComment()
        {
            // Every line after the first used to land outside the comment, so the generated file did not compile.
            var generated = GenerateWithProc(RegenBillingDiscoveryFailedTwice, () => { });

            Assert.That(generated, Does.Contain(FlattenedComment));
        }

        [Test]
        public void GenerateCode_MultiLineReturnModelErrorOnEf6_KeepsTheWholeErrorInsideTheComment()
        {
            var generated = GenerateWithProc(RegenBillingDiscoveryFailedTwice, () => Settings.TemplateType = TemplateType.Ef6);

            Assert.That(generated, Does.Contain(FlattenedComment));
        }

        private static string GenerateWithProc(string procRow, Action configure)
        {
            var payload = File.ReadAllText(DocSampleRunner.SchemaPath(DocSampleRunner.Schema.Extras))
                .Replace("</StoredProcedures>", procRow + "</StoredProcedures>");
            return DocSampleRunner.GenerateFromPayload(payload, configure);
        }
    }
}
