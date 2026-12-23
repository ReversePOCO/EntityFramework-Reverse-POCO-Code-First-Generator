using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     Builds the XML the efrpg tool would send for a small schema, so a fixture can state only the columns, keys and
    ///     indexes it is about. XElement does the escaping, which the names with quotes in them need.
    /// </summary>
    public static class PayloadXml
    {
        public static XElement Column(string table, int ordinal, string name, string type = "int", bool isNullable = false, int primaryKeyOrdinal = 0,
            string defaultValue = "", string schema = "dbo")
        {
            return new XElement("Row",
                new XAttribute("schemaName", schema), new XAttribute("tableName", table), new XAttribute("isView", false), new XAttribute("isSynonym", false),
                new XAttribute("ordinal", ordinal), new XAttribute("columnName", name), new XAttribute("typeName", type), new XAttribute("isNullable", isNullable),
                new XAttribute("maxLength", 0), new XAttribute("precision", 0), new XAttribute("scale", 0), new XAttribute("dateTimePrecision", 0),
                new XAttribute("isIdentity", false), new XAttribute("isComputed", false), new XAttribute("isRowGuid", false),
                new XAttribute("generatedAlwaysType", 0), new XAttribute("isStoreGenerated", false),
                new XAttribute("primaryKey", primaryKeyOrdinal > 0), new XAttribute("primaryKeyOrdinal", primaryKeyOrdinal),
                new XAttribute("isForeignKey", false), new XAttribute("synonymTriggerName", ""), new XAttribute("default", defaultValue));
        }

        public static XElement ForeignKey(string name, string fkTable, string fkColumn, string pkTable, string pkColumn, int ordinal = 1,
            bool isNotEnforced = false)
        {
            return new XElement("Row",
                new XAttribute("constraintName", name), new XAttribute("parentName", ""), new XAttribute("childName", ""),
                new XAttribute("pkSchema", "dbo"), new XAttribute("pkTableName", pkTable), new XAttribute("pkColumn", pkColumn),
                new XAttribute("fkSchema", "dbo"), new XAttribute("fkTableName", fkTable), new XAttribute("fkColumn", fkColumn),
                new XAttribute("ordinal", ordinal), new XAttribute("cascadeOnDelete", false), new XAttribute("isNotEnforced", isNotEnforced),
                new XAttribute("hasUniqueConstraint", false));
        }

        public static XElement Index(string table, string name, string column, bool isPrimaryKey = false, bool isUnique = true, int keyOrdinal = 1, int columnCount = 1,
            bool isConstraint = true)
        {
            return new XElement("Row",
                new XAttribute("schema", "dbo"), new XAttribute("tableName", table), new XAttribute("indexName", name), new XAttribute("keyOrdinal", keyOrdinal),
                new XAttribute("columnName", column), new XAttribute("columnCount", columnCount), new XAttribute("isUnique", isUnique),
                new XAttribute("isPrimaryKey", isPrimaryKey), new XAttribute("isUniqueConstraint", isUnique && isConstraint && !isPrimaryKey),
                new XAttribute("isClustered", isPrimaryKey), new XAttribute("filterDefinition", ""), new XAttribute("includedColumns", ""));
        }

        /// <summary>
        ///     The whole payload. <paramref name="sections" /> are any other sections the fixture needs, such as
        ///     &lt;Triggers&gt;, already filled in.
        /// </summary>
        public static string Result(XElement[] columns, XElement[] foreignKeys = null, XElement[] indexes = null, params XElement[] sections)
        {
            var result = new XElement("EfrpgResult",
                new XAttribute("schemaVersion", 2), new XAttribute("toolVersion", "1.1.0"), new XAttribute("defaultSchema", "dbo"),
                new XAttribute("databaseDetails", ""), new XAttribute("includeSchema", true), new XAttribute("canReadStoredProcedures", true),
                new XAttribute("hasIdentityColumnSupport", true), new XAttribute("doNotSpecifySizeForMaxLength", false),
                new XElement("Licence", new XAttribute("status", "Valid"), new XAttribute("file", ""), new XAttribute("registeredTo", ""),
                    new XAttribute("company", ""), new XAttribute("licenceType", "Commercial"), new XAttribute("numLicences", 1),
                    new XAttribute("validUntil", "31 DEC 9999")),
                new XElement("Tables", columns.Cast<object>().ToArray()),
                new XElement("ForeignKeys", (foreignKeys ?? new XElement[0]).Cast<object>().ToArray()),
                new XElement("Indexes", (indexes ?? new XElement[0]).Cast<object>().ToArray()),
                new XElement("ExtendedProperties"), new XElement("Sequences"), new XElement("Triggers"), new XElement("MemoryOptimisedTables"),
                new XElement("StoredProcedures"), new XElement("Errors"));

            foreach (var section in sections)
            {
                result.Element(section.Name)?.Remove();
                result.Add(section);
            }

            return result.ToString();
        }

        /// <summary>
        ///     One generated class: from <paramref name="start" /> to the brace that closes it.
        /// </summary>
        public static string ClassStarting(string generated, string start)
        {
            var match = Regex.Match(generated, Regex.Escape(start) + @"\b.*?\n    }\n", RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, start + " was not generated");
            return match.Value;
        }
    }
}
