using Efrpg;
using Efrpg.LanguageMapping;
using Efrpg.Templates;
using Generator.Tests.Common;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     Each EF Core template type has to report its own version, so the version gated features (SqlVector, and
    ///     anything added later for a newer EF Core) switch on for that version and every later one.
    /// </summary>
    [TestFixture, NonParallelizable]
    [Category(Constants.CI)]
    public class TemplateTypeVersionTests
    {
        private TemplateType _originalTemplateType;

        [SetUp]
        public void SetUp()
        {
            _originalTemplateType = Settings.TemplateType;
        }

        [TearDown]
        public void TearDown()
        {
            Settings.TemplateType = _originalTemplateType;
        }

        [TestCase(TemplateType.Ef6,      0)]
        [TestCase(TemplateType.EfCore8,  8)]
        [TestCase(TemplateType.EfCore9,  9)]
        [TestCase(TemplateType.EfCore10, 10)]
        [TestCase(TemplateType.EfCore11, 11)]
        public void EfCoreVersion_MatchesTheTemplateType(TemplateType templateType, int expected)
        {
            Settings.TemplateType = templateType;

            Assert.That(Settings.EfCoreVersion(), Is.EqualTo(expected));
            Assert.That(Settings.IsEfCore11Plus(), Is.EqualTo(expected >= 11));
        }

        [TestCase(TemplateType.EfCore9,  "byte[]")]
        [TestCase(TemplateType.EfCore10, "SqlVector<float>")]
        [TestCase(TemplateType.EfCore11, "SqlVector<float>")]
        public void VectorColumn_MapsToSqlVectorFromEfCore10(TemplateType templateType, string expected)
        {
            Settings.TemplateType = templateType;

            Assert.That(new SqlServerToCSharp().GetMapping()["vector"], Is.EqualTo(expected));
        }

        [Test]
        public void EfCore11_UsesTheEfCoreTemplate()
        {
            Settings.TemplateType = TemplateType.EfCore11;

            Assert.That(TemplateFactory.Create(), Is.InstanceOf<TemplateEfCore8>());
        }
    }
}
