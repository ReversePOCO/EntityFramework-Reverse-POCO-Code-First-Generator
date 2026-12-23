using System.Collections.Generic;
using Efrpg;
using Efrpg.Filtering;
using Efrpg.Readers;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     An enum member's name comes from a row of data, not from an identifier someone chose, so it can start with a digit,
    ///     hold a hyphen, or match another row once the spaces are gone.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class EnumBuilderTests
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

        [SetUp]
        public void SetUp()
        {
            Settings.UsePascalCaseForEnumMembers = true;
        }

        private static List<EnumerationMember> Members(params string[] names)
        {
            var rows = new RawEnum { Index = 0 };
            foreach (var name in names)
                rows.Rows.Add(new RawEnumRow { Name = name, Value = (rows.Rows.Count + 1).ToString() });

            return EnumBuilder.Build(new List<EnumerationSettings> { new EnumerationSettings { Name = "Status", NameField = "Name", ValueField = "Id" } }, new List<RawEnum> { rows })[0].Items;
        }

        [Test]
        public void Build_NameStartingWithADigit_IsPrefixed()
        {
            var members = Members("24 Hours");

            Assert.That(members[0].Key, Is.EqualTo("C24Hours"));
        }

        [Test]
        public void Build_NamesThatMatchOnceTheSpacesAreGone_AreMadeUnique()
        {
            var members = Members("In Progress", "InProgress", "Done");

            Assert.That(members.ConvertAll(x => x.Key), Is.EqualTo(new[] { "InProgress", "InProgress1", "Done" }));
        }

        [TestCase("Semi-Annual",      "Semi_Annual")]
        [TestCase("Semi\u00A0Annual", "SemiAnnual")]
        [TestCase("Semi\tAnnual",     "SemiAnnual")]
        [TestCase("class",            "@class")]
        public void Build_NameKeptInItsOwnCase_IsAnIdentifier(string name, string expected)
        {
            Settings.UsePascalCaseForEnumMembers = false;

            var members = Members(name);

            Assert.That(members[0].Key, Is.EqualTo(expected));
        }

        [Test]
        public void Build_GroupStartingWithADigit_GivesTheEnumAPrefix()
        {
            var specs = new List<EnumerationSettings> { new EnumerationSettings { Name = "{GroupField}Status", NameField = "Name", ValueField = "Id", GroupField = "Year" } };
            var rows = new RawEnum { Index = 0, Rows = { new RawEnumRow { Name = "Open", Value = "1", Group = "2024" } } };

            var enumeration = EnumBuilder.Build(specs, new List<RawEnum> { rows })[0];

            Assert.That(enumeration.EnumName, Is.EqualTo("C2024Status"));
        }

        [TestCase("Path C:\\Users", "[Description(\"Path C:\\\\Users\")]")]
        [TestCase("two\r\nlines",   "[Description(\"two\\r\\nlines\")]")]
        [TestCase("a \"quote\"",    "[Description(\"a \\\"quote\\\"\")]")]
        [TestCase("two\u2028lines", "[Description(\"two\\u2028lines\")]")]
        [TestCase("two\u2029lines", "[Description(\"two\\u2029lines\")]")]
        [TestCase("two\u0085lines", "[Description(\"two\\u0085lines\")]")]
        public void Build_DescriptionACSharpStringMustEscape_IsEscaped(string description, string expected)
        {
            var specs = new List<EnumerationSettings> { new EnumerationSettings { Name = "Status", NameField = "Name", ValueField = "Id", DescriptionField = "Text" } };
            var rows = new RawEnum { Index = 0, Rows = { new RawEnumRow { Name = "Open", Value = "1", AllValues = { ["Text"] = description } } } };

            var member = EnumBuilder.Build(specs, new List<RawEnum> { rows })[0].Items[0];

            Assert.That(member.Attributes, Does.Contain(expected));
        }
    }
}
