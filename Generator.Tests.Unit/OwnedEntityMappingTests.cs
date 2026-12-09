using System.Collections.Generic;
using Efrpg;
using Generator.Tests.Common;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    [TestFixture]
    [Category(Constants.CI)]
    public class OwnedEntityMappingTests
    {
        [TestCase("Address_", "Address_City", "AddressCity", "City")]
        [TestCase("Адрес_", "Адрес_Город", "АдресГород", "Город")]
        public void ApplyOwnedEntityMappings_PrefixedColumn_StripsThePrefixFromThePropertyName(string prefix, string dbName, string nameHumanCase,
            string expected)
        {
            var table  = new Table(null, new Schema("dbo"), "Customer", false) { NameHumanCase = "Customer" };
            var column = new Column { DbName = dbName, NameHumanCase = nameHumanCase, ParentTable = table };
            table.Columns.Add(column);
            var mapping = new OwnedEntityMapping { Schema = "dbo", Table = "Customer", ColumnPrefix = prefix, PropertyName = "Address", PropertyType = "Address" };

            Settings.ApplyOwnedEntityMappings(table, new List<OwnedEntityMapping> { mapping });

            Assert.That(column.OwnedEntityPropertyName, Is.EqualTo(expected));
        }
    }
}
