using Efrpg;
using Generator.Tests.Common;
using Generator.Tests.Unit.DocSamples;
using NUnit.Framework;
using static Generator.Tests.Unit.PayloadXml;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     Settings.IncludeConnectionSettingComments writes the connection string into the generated file, which usually ends up
    ///     in source control, so no spelling of the password may survive.
    /// </summary>
    [TestFixture]
    [Category(Constants.CI)]
    public class ConnectionStringCommentTests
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

        [TestCase("Server=x;Password=hunter2;Database=d")]
        [TestCase("Server=x;Pwd=hunter2;Database=d")]
        [TestCase("Server=x;PSW=hunter2;Database=d")]
        [TestCase("Server=x;Password = hunter2;Database=d")]
        [TestCase("Server=x;Password=\"hun;hunter2\";Database=d")]
        [TestCase("Server=x;Password='hun;hunter2';Database=d")]
        [TestCase("Server=x;Password=\"a\"\";hunter2\";Database=d")]
        [TestCase("Server=x;Password=a\"b;Database=d;Pwd=hunter2")]
        [TestCase("Server=x;Password=a\"hunter2;Database=d")]
        public void GenerateCode_ConnectionStringComment_HidesThePasswordAndKeepsTheRest(string connectionString)
        {
            var payload = Result(new[] { Column("T", 1, "Id", primaryKeyOrdinal: 1) });

            var generated = DocSampleRunner.GenerateFromPayload(payload, () =>
            {
                Settings.IncludeConnectionSettingComments = true;
                Settings.OnConfiguration = OnConfiguration.Omit; // The context would otherwise contain it by design
                Settings.ConnectionString = connectionString;
            });

            Assert.That(generated, Does.Contain("Server=x;").And.Contain("password=**zapped**;"));
            Assert.That(generated, Does.Contain("Database=d"));
            Assert.That(generated, Does.Not.Contain("hunter2"));
        }
    }
}
