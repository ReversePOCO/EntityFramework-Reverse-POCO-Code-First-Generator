using Efrpg;
using Efrpg.Templates;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;
using static Generator.Tests.Unit.PayloadXml;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     The generated factory creates the context with its parameterless constructor, so when that constructor is turned off,
    ///     and no partial class can supply one, a factory cannot compile.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class ContextFactoryTests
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

        private static string Generate(TemplateType templateType, bool parameterlessConstructor, string contextModifiers)
        {
            return DocSampleRunner.GenerateFromPayload(Result(new[] { Column("T", 1, "Id", primaryKeyOrdinal: 1) }), () =>
            {
                Settings.TemplateType = templateType;
                Settings.AddIDbContextFactory = true;
                Settings.AddParameterlessConstructorToDbContext = parameterlessConstructor;
                Settings.DbContextClassModifiers = contextModifiers;
            });
        }

        [TestCase(TemplateType.EfCore8)]
        [TestCase(TemplateType.Ef6)]
        public void GenerateCode_NoParameterlessConstructor_HasNoFactory(TemplateType templateType)
        {
            var generated = Generate(templateType, false, "public");

            Assert.That(generated, Does.Not.Contain("MyDbContextFactory"));
        }

        [TestCase(TemplateType.EfCore8)]
        [TestCase(TemplateType.Ef6)]
        public void GenerateCode_NoParameterlessConstructorButAPartialContext_KeepsTheFactory(TemplateType templateType)
        {
            // The user's half of the partial class can declare the constructor, and then the factory works.
            var generated = Generate(templateType, false, "public partial");

            Assert.That(generated, Does.Contain("class MyDbContextFactory"));
        }

        [TestCase(TemplateType.EfCore8)]
        [TestCase(TemplateType.Ef6)]
        public void GenerateCode_ParameterlessConstructor_HasAFactory(TemplateType templateType)
        {
            var generated = Generate(templateType, true, "public");

            Assert.That(generated, Does.Contain("class MyDbContextFactory"));
        }

        [TestCase(TemplateType.EfCore8)]
        [TestCase(TemplateType.Ef6)]
        public void GenerateCode_ParameterlessConstructorSetting_AppliesToEf6AndEfCore(TemplateType templateType)
        {
            var on = Generate(templateType, true, "public");
            var off = Generate(templateType, false, "public");

            Assert.That(on, Does.Contain("public MyDbContext()"));
            Assert.That(off, Does.Not.Contain("public MyDbContext()"));
        }
    }
}
