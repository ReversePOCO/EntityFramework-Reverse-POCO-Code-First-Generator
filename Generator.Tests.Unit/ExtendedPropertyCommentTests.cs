using System.Xml.Linq;
using Efrpg;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;
using static Generator.Tests.Unit.PayloadXml;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     An extended property is written into a /// comment, so each of its lines has to start with one. C# ends a line at
    ///     three characters besides \r and \n, and text pasted from a web page can hold them.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class ExtendedPropertyCommentTests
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

        private static string Generate(string column, string text)
        {
            var payload = Result(new[] { Column("T", 1, "Id", primaryKeyOrdinal: 1) }, null, null,
                new XElement("ExtendedProperties", new XElement("Row",
                    new XAttribute("schemaName", "dbo"), new XAttribute("tableName", "T"), new XAttribute("columnName", column),
                    new XAttribute("propertyName", "MS_Description"), new XAttribute("extendedProperty", text))));

            return DocSampleRunner.GenerateFromPayload(payload, () => Settings.IncludeExtendedPropertyComments = CommentsStyle.InSummaryBlock);
        }

        [TestCase("",   "\r\n")]
        [TestCase("",   "\u0085")]
        [TestCase("",   "\u2028")]
        [TestCase("",   "\u2029")]
        [TestCase("Id", "\r\n")]
        [TestCase("Id", "\u0085")]
        [TestCase("Id", "\u2028")]
        [TestCase("Id", "\u2029")]
        public void GenerateCode_ExtendedPropertyHoldingALineBreak_IsACommentOnEveryLine(string column, string lineBreak)
        {
            var generated = Generate(column, "two" + lineBreak + "lines");

            Assert.That(generated, Does.Match(@"/// two\r?\n +/// lines\r?\n"));
        }
    }
}
