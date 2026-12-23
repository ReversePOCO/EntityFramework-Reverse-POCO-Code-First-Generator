using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Efrpg.Readers;

namespace Efrpg
{
    public class Column : EntityName
    {
        public string DisplayName; // Name used in the data annotation [Display(Name = "<DisplayName> goes here")]
        public bool OverrideModifier = false; // Adds 'override' to the property declaration
        public List<string> Attributes = new List<string>(); // List of attributes to add to this columns poco property
        public bool Hidden; // If true, does not generate any code for this column.
        public bool IsShadowProperty; // Hidden, but part of a foreign key, which EF Core maps without a property on the entity.
        public bool ExistsInBaseClass; // If true, does not generate the property for this column as it will exist in a base class

        public int Scale;
        public string PropertyType;
        public string SqlPropertyType;

        public int DateTimePrecision;
        public string Default;
        public string HasDefaultValueSql; // Set for sequence defaults (NEXT VALUE FOR); always emitted in config
        public string DefaultSql;         // Raw SQL default (brackets removed) for regular defaults; emitted when Settings.GenerateHasDefaultValueSql = true
        public bool? DefaultIsExpression; // From the efrpg tool: true when the catalogue marks the default as an expression (MySQL). Null from a tool too old to say
        public int MaxLength;
        public int Precision;
        public int Ordinal;
        public int PrimaryKeyOrdinal;
        public string ExtendedProperty;
        public Dictionary<string, string> ExtendedProperties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string Description; // Raw description text used for HasComment / [Comment]
        public string SummaryComments;
        public string InlineComments;
        public string UniqueIndexName;
        public bool AllowEmptyStrings = true;

        public bool IsIdentity;
        public bool IsRowGuid;
        public bool IsComputed;
        public ColumnGeneratedAlwaysType GeneratedAlwaysType;
        public bool IsNullable;
        public bool IsPrimaryKey;
        public bool IsUniqueConstraint;
        public bool IsUnique;
        public bool IsStoreGenerated;
        public bool IsRowVersion;
        public bool IsConcurrencyToken; //  Manually set via callback
        public bool IsFixedLength;
        public bool IsUnicode;
        public bool IsMaxLength;
        public bool IsForeignKey;
        public bool IsSpatial;
        public bool IsPartial;
        public bool ExcludePropertyConfiguration; // Set when JsonColumnMapping.ExcludePropertyConfiguration is true
        public bool IsJsonMapped;                  // Set when PropertyType is overridden by a JsonColumnMapping
        public string OwnedEntityPropertyName; // Set by OwnedEntityMapping: the property name this column maps to within the owned entity
        public string OwnedEntityConfig;       // Fluent config line for use inside a builder.OwnsOne(...) block

        public string Config;
        public List<string> ConfigFk = new List<string>();
        public List<PropertyAndComments> EntityFk = new List<PropertyAndComments>();

        public List<RawIndex> Indexes = new List<RawIndex>();

        public Table ParentTable;

        public static List<string> NotNullable =>
            new List<string>
            {
                Settings.AllowNullStrings ? "" : "string",
                Settings.AllowNullStrings ? "" : "byte[]",
                "datatable",
                "system.data.datatable",
                "object",
                "microsoft.sqlserver.types.sqlgeography",
                "microsoft.sqlserver.types.sqlgeometry",
                "sqlgeography",
                "sqlgeometry",
                "system.data.entity.spatial.dbgeography",
                "system.data.entity.spatial.dbgeometry",
                "dbgeography",
                "dbgeometry",
                "system.data.entity.hierarchy.hierarchyid",
                "hierarchyid",
                "nettopologysuite.geometries.point",
                "nettopologysuite.geometries.geometry"
            };
        
        public static readonly List<string> StoredProcedureNotNullable = new List<string>
        {
            "string",
            "byte[]",
            "datatable",
            "system.data.datatable",
            "object",
            "microsoft.sqlserver.types.sqlgeography",
            "microsoft.sqlserver.types.sqlgeometry",
            "sqlgeography",
            "sqlgeometry",
            "system.data.entity.spatial.dbgeography",
            "system.data.entity.spatial.dbgeometry",
            "dbgeography",
            "dbgeometry",
            "system.data.entity.hierarchy.hierarchyid",
            "hierarchyid",
            "nettopologysuite.geometries.point",
            "nettopologysuite.geometries.geometry"
        };

        public static readonly List<string> CanUseSqlServerIdentityColumn = new List<string>
        {
            "sbyte",
            "short",
            "smallint",
            "int",
            "long"
        };
        
        public static readonly List<string> ExcludedHasColumnType = new List<string>
        {
            "user-defined"
        };

        public void ResetNavigationProperties()
        {
            ConfigFk = new List<string>();
            EntityFk = new List<PropertyAndComments>();
        }

        public bool IsColumnNullable()
        {
            if (!IsNullable) return false;
            // Everything in NotNullable is a reference type, and AllowNullStrings is what switches its '?' annotation on
            if (NotNullable.Contains(PropertyType.ToLower())) return Settings.AllowNullStrings;
            // JSON-mapped types are reference types (classes); only make nullable when AllowNullStrings is enabled
            if (IsJsonMapped && !Settings.AllowNullStrings) return false;
            return true;
        }

        public void CleanUpDefault()
        {
            if (string.IsNullOrWhiteSpace(Default) || IsSpatial)
            {
                Default = string.Empty;
                return;
            }

            // Oracle's DATA_DEFAULT keeps whatever whitespace followed the default in the DDL
            Default = Default.Trim();

            // Remove outer brackets, but only a pair that encloses the whole default: SQL Server stores
            // DEFAULT (1+2) as ((1)+(2)), and stripping its first and last characters again would leave 1)+(2
            while (Default.Length > 2 && IsEnclosedInOneBracketPair(Default))
            {
                Default = Default.Substring(1, Default.Length - 2).Trim();
            }

            // Check for sequence
            var lower = Default.ToLower();
            if (lower.Contains("next value for"))
            {
                HasDefaultValueSql = Default.Trim();
                Default = string.Empty;
                return;
            }

            // PostgreSQL reports a column default with its type cast attached: 'Hello world'::character varying,
            // NULL::character varying, '{}'::text[]. The cast has to come off before the value becomes C#, or it
            // ends up inside the generated string literal. Only PostgreSQL: in T-SQL :: is a static method call, as in
            // hierarchyid::GetRoot().
            var isPostgres = Settings.DatabaseType == DatabaseType.PostgreSQL;
            var rawDefault = Default;
            if (isPostgres)
                Default = StripPostgresCast(Default);

            // Remove unicode prefix. MySQL reports a literal without its quotes, so there a leading N is part of the value
            if (IsUnicode && Settings.DatabaseType != DatabaseType.MySql && Default.StartsWith("N'", StringComparison.Ordinal))
                Default = Default.Substring(1, Default.Length - 1);

            // Save raw SQL default (brackets and unicode prefix removed) before C# conversion. PostgreSQL keeps
            // its cast here: it is valid SQL, and HasDefaultValueSql emits this verbatim.
            DefaultSql = isPostgres ? rawDefault.Trim() : Default.Trim();

            lower = Default.ToLower();
            var lowerPropertyType = PropertyType.ToLower();

            // Ignore defaults we cannot interpret (we would need SQL to C# compiler)
            if (lower.StartsWith("create default"))
            {
                DefaultSql = string.Empty;
                Default = string.Empty;
                return;
            }

            // A default that is SQL rather than a literal - SUSER_SNAME(), CURRENT_USER, now(), SYSDATE + 30 - has no
            // C# form. As a string it would store the function's name, and dropped it would store the CLR default, so
            // it goes to HasDefaultValueSql: EF Core then leaves the column out of the INSERT and the database runs it.
            if (IsExpressionDefault(Default) && !HasCSharpEquivalent(lower, lowerPropertyType))
            {
                HasDefaultValueSql = DefaultSql;
                Default = string.Empty;
                return;
            }

            // PostgreSQL arrays. EF Core will not save a null into a NOT NULL array even with HasDefaultValueSql, so a
            // literal that can be read is written in C#, and only what cannot be read safely is left to the database.
            if (lowerPropertyType.EndsWith("[]") && lowerPropertyType != "byte[]")
            {
                var array = PostgresArrayLiteralToCSharp(Default, PropertyType.Substring(0, PropertyType.Length - 2));
                if (array != null)
                {
                    Default = array;
                }
                else
                {
                    HasDefaultValueSql = DefaultSql;
                    Default = string.Empty;
                }
                return;
            }

            var quotedLiteral = QuotedLiteral.Match(Default);
            var isBitLiteral = quotedLiteral.Success && char.ToLowerInvariant(Default[0]) == 'b';
            if (quotedLiteral.Success)
                Default = string.Format("\"{0}\"", quotedLiteral.Groups["value"].Value.Replace("''", "'"));

            lower = Default.ToLower();

            // Cleanup default
            switch (lowerPropertyType)
            {
                case "bool":
                    if (lower == "null")
                    {
                        DefaultSql = string.Empty;
                        Default = string.Empty;
                        break;
                    }
                    Default = (Default == "0" || lower == "\"0\"" || lower == "\"false\"" || lower == "false") ? "false" : "true";
                    break;

                case "string":
                case "datetime":
                case "datetime2":
                case "system.datetime":
                case "timespan":
                case "system.timespan":
                case "datetimeoffset":
                case "system.datetimeoffset":
                    // MySQL reports a literal unquoted, so there a leading double quote is part of the value
                    if (Default.First() != '"' || (Settings.DatabaseType == DatabaseType.MySql && !quotedLiteral.Success))
                        Default = string.Format("\"{0}\"", Default);
                    if (Default.IndexOfAny(new[] { '\\', '\r', '\n', '\u0085', '\u2028', '\u2029' }) >= 0)
                        Default = string.Format("@\"{0}\"",
                            Default.Substring(1, Default.Length - 2)
                                .Replace("\"", "\"\"")); // #893 A verbatim literal escapes a double quote by doubling it
                    else
                        Default = string.Format("\"{0}\"",
                            Default.Substring(1, Default.Length - 2)
                                .Replace("\"", "\\\"")); // #281 Default values must be escaped if contain double quotes
                    break;

                case "long":
                case "short":
                case "int":
                case "double":
                case "float":
                case "decimal":
                case "byte":
                case "guid":
                case "system.guid":
                    if (Default.First() == '\"' && Default.Last() == '\"' && Default.Length > 2)
                        Default = Default.Substring(1, Default.Length - 2);
                    if (isBitLiteral)
                        Default = BitLiteral.IsMatch(Default) ? Convert.ToUInt64(Default, 2).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    if (lowerPropertyType == "double" || lowerPropertyType == "float" || lowerPropertyType == "decimal")
                    {
                        Default = CompleteDecimalPoint(Default);
                        if (NotANumber.IsMatch(Default))
                        {
                            HasDefaultValueSql = DefaultSql;
                            Default = string.Empty;
                        }
                    }
                    break;

                case "byte[]":
                case "system.data.entity.spatial.dbgeography":
                case "system.data.entity.spatial.dbgeometry":
                case "nettopologysuite.geometries.point":
                case "nettopologysuite.geometries.geometry":
                    DefaultSql = string.Empty;
                    Default = string.Empty;
                    break;

                default:
                    // inet, bit, tsvector, hierarchyid and the like. A number is the only literal C# could assign to any of
                    // them, and only to oid or tinyint.
                    if (NumericLiteral.IsMatch(Default))
                        break;
                    if (lower == "null")
                        DefaultSql = string.Empty;
                    else
                        HasDefaultValueSql = DefaultSql;
                    Default = string.Empty;
                    break;
            }

            if (string.IsNullOrWhiteSpace(Default))
            {
                Default = string.Empty;
                return;
            }

            // Validate default. A date or time is a C# string literal by now, which TryParse rejects for its quotes
            var literalValue = Default.TrimStart('@').Trim('"');
            switch (lowerPropertyType)
            {
                case "long":
                    long l;
                    if (!long.TryParse(Default, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
                        Default = string.Empty;
                    break;

                case "short":
                    short s;
                    if (!short.TryParse(Default, NumberStyles.Integer, CultureInfo.InvariantCulture, out s))
                        Default = string.Empty;
                    break;

                case "int":
                    int i;
                    if (!int.TryParse(Default, NumberStyles.Integer, CultureInfo.InvariantCulture, out i))
                        Default = string.Empty;
                    break;

                case "datetime":
                case "datetime2":
                case "system.datetime":
                    DateTime dt;
                    if (!DateTime.TryParse(literalValue, out dt))
                        Default = (lower.Contains("getdate()") || lower.Contains("sysdatetime"))
                            ? "DateTime.Now"
                            : (lower.Contains("getutcdate()") || lower.Contains("sysutcdatetime"))
                                ? "DateTime.UtcNow"
                                : string.Empty;
                    else
                        Default = string.Format("DateTime.Parse({0})", Default);
                    break;

                case "datetimeoffset":
                case "system.datetimeoffset":
                    DateTimeOffset dto;
                    if (!DateTimeOffset.TryParse(literalValue, out dto))
                        Default = (lower.Contains("getdate()") || lower.Contains("sysdatetimeoffset"))
                            ? "DateTimeOffset.Now"
                            : (lower.Contains("getutcdate()") || lower.Contains("sysutcdatetime"))
                                ? "DateTimeOffset.UtcNow"
                                : string.Empty;
                    else
                        Default = string.Format("DateTimeOffset.Parse({0})", Default);
                    break;

                case "timespan":
                case "system.timespan":
                    TimeSpan ts;
                    Default = TimeSpan.TryParse(literalValue, out ts)
                        ? string.Format("TimeSpan.Parse({0})", Default)
                        : string.Empty;
                    break;

                case "double":
                    double d;
                    if (!double.TryParse(Default, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                        Default = string.Empty;
                    break;

                case "float":
                    float f;
                    if (!float.TryParse(Default, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                        Default = string.Empty;
                    else
                        Default += "f";
                    break;

                case "decimal":
                    decimal dec;
                    if (!decimal.TryParse(Default, NumberStyles.Float, CultureInfo.InvariantCulture, out dec))
                        Default = string.Empty;
                    else
                        Default += "m";
                    break;

                case "byte":
                    byte b;
                    if (!byte.TryParse(Default, NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
                        Default = string.Empty;
                    break;

                case "bool":
                    bool x;
                    if (!bool.TryParse(Default, out x))
                        Default = string.Empty;
                    break;

                case "string":
                    if (lower.Contains("newid()") || lower.Contains("newsequentialid()"))
                        Default = "Guid.NewGuid().ToString()";
                    if (lower.StartsWith("space("))
                        Default = "\"\"";
                    if (lower == "null")
                    {
                        DefaultSql = string.Empty;
                        Default = string.Empty;
                    }
                    break;

                case "guid":
                case "system.guid":
                    // gen_random_uuid() is PostgreSQL's newid(); uuid_generate_v4() is the uuid-ossp spelling.
                    if (lower.Contains("newid()") || lower.Contains("gen_random_uuid()") || lower.Contains("uuid_generate_v4()"))
                        Default = "Guid.NewGuid()";
                    else if (lower.Contains("null"))
                        Default = "null";
                    else
                        Default = string.Format("Guid.Parse(\"{0}\")", Default);
                    break;
            }
        }

        // A trailing ::type, allowing for a schema qualifier, a quoted type name and any number of array markers.
        // Anchored at the end so a :: inside the value itself - 'a::b'::text - is left alone.
        private static readonly Regex PostgresCastSuffix =
            new Regex(@"::\s*(""[^""]*""|[A-Za-z_][A-Za-z0-9_ ]*)(\.(""[^""]*""|[A-Za-z_][A-Za-z0-9_ ]*))*(\s*\[\s*\])*\s*$");

        /// <summary>
        ///     Removes PostgreSQL's trailing type cast from a default value. Casts can be chained
        ///     (<c>'x'::text::varchar</c>), so this strips until there is nothing left to strip.
        /// </summary>
        private static string StripPostgresCast(string value)
        {
            while (true)
            {
                var stripped = PostgresCastSuffix.Replace(value, string.Empty).TrimEnd();
                if (stripped.Length == 0 || stripped == value)
                    return value.Trim();

                value = stripped;
            }
        }

        // A quoted SQL string literal, optionally prefixed: N'x' (SQL Server), E'x' (PostgreSQL), B'1' and X'00'
        // (bit and hex). A doubled quote is an escaped one, so 'it''s' is a single literal and 'a' + 'b' is not.
        private static readonly Regex QuotedLiteral =
            new Regex(@"^[NnEeBbXx]?'(?<value>(?:[^']|'')*)'$", RegexOptions.Singleline);

        private static readonly Regex NumericLiteral = new Regex(@"^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$");
        private static readonly Regex HexLiteral     = new Regex(@"^0[xX][0-9A-Fa-f]*$");
        private static readonly Regex BitLiteral     = new Regex(@"^[01]{1,64}$");
        private static readonly Regex NotANumber     = new Regex(@"^[+-]?(?:nan|inf|infinity)$", RegexOptions.IgnoreCase);
        private static readonly Regex TrailingPoint  = new Regex(@"\.(?!\d)");

        // What a MySQL default looks like when it is an expression: a function call or a date keyword. Only used
        // with an efrpg older than 1.2.0, which does not pass on the catalogue's own DEFAULT_GENERATED flag.
        private static readonly Regex MySqlExpressionText =
            new Regex(@"^(?:[A-Za-z_][\w$.]*\s*\(.*\)|current_(?:timestamp|date|time)|localtime(?:stamp)?)$",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

        /// <summary>
        ///     SQL accepts 1. and 1.e3 as numbers. C# needs a digit after the point.
        /// </summary>
        public static string CompleteDecimalPoint(string number)
        {
            return TrailingPoint.Replace(number, ".0");
        }

        /// <summary>
        ///     True when the default is SQL to be run by the database rather than a literal value.
        /// </summary>
        /// <remarks>
        ///     Decided by what a literal looks like, not by a list of functions, which could never be complete. Every
        ///     database but MySQL quotes its string literals, so anything that is not a quoted string, a number, hex,
        ///     NULL, TRUE or FALSE is SQL. MySQL reports 'fallback' as the bare text fallback, which is why efrpg sends
        ///     the catalogue's answer for MySQL and this falls back to the text only for an older tool.
        /// </remarks>
        private bool IsExpressionDefault(string value)
        {
            if (Settings.DatabaseType == DatabaseType.MySql)
                return DefaultIsExpression ?? MySqlExpressionText.IsMatch(value);

            return DefaultIsExpression == true || !IsSqlLiteral(value);
        }

        private static bool IsSqlLiteral(string value)
        {
            if (QuotedLiteral.IsMatch(value) || NumericLiteral.IsMatch(value) || HexLiteral.IsMatch(value))
                return true;

            switch (value.ToLowerInvariant())
            {
                case "null":
                case "true":
                case "false":
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        ///     SQL functions with a C# equivalent, which is generated in the entity's constructor instead. For dates the
        ///     function has to be the whole default: DATEADD(DAY, 30, SYSUTCDATETIME()) is not SYSUTCDATETIME().
        /// </summary>
        /// <remarks>
        ///     EF6 is the exception for dates. It has no HasDefaultValueSql, so it cannot leave a date to the database,
        ///     and the approximate current time it has always generated for any default containing one beats the
        ///     DateTime.MinValue it would otherwise insert.
        ///     NEWSEQUENTIALID() has no equivalent. Guid.NewGuid() is random, and EF inserts a value already set in the
        ///     constructor, so the database would never generate the sequential GUID the column asks for.
        /// </remarks>
        private static bool HasCSharpEquivalent(string lowerSql, string lowerPropertyType)
        {
            switch (lowerPropertyType)
            {
                case "datetime":
                case "datetime2":
                case "system.datetime":
                    if (Settings.IsEf6())
                        return lowerSql.Contains("getdate()") || lowerSql.Contains("sysdatetime") || lowerSql.Contains("getutcdate()") || lowerSql.Contains("sysutcdatetime");
                    return lowerSql == "getdate()" || lowerSql == "sysdatetime()" || lowerSql == "getutcdate()" || lowerSql == "sysutcdatetime()";

                case "datetimeoffset":
                case "system.datetimeoffset":
                    if (Settings.IsEf6())
                        return lowerSql.Contains("getdate()") || lowerSql.Contains("sysdatetimeoffset") || lowerSql.Contains("getutcdate()") || lowerSql.Contains("sysutcdatetime");
                    return lowerSql == "getdate()" || lowerSql == "sysdatetimeoffset()" || lowerSql == "getutcdate()" || lowerSql == "sysutcdatetime()";

                case "string":
                    return lowerSql.Contains("newid()") || lowerSql.Contains("newsequentialid()") || lowerSql.StartsWith("space(");

                case "guid":
                case "system.guid":
                    return lowerSql.Contains("newid()") || lowerSql.Contains("gen_random_uuid()") || lowerSql.Contains("uuid_generate_v4()");

                default:
                    return false;
            }
        }

        /// <summary>
        ///     C# for a one-dimensional PostgreSQL array literal such as '{1,2}' or '{a,"b c"}'. Null when it has NULL
        ///     elements, nesting or escapes, or an element type with no simple C# literal: those are left to the database.
        /// </summary>
        private static string PostgresArrayLiteralToCSharp(string sqlLiteral, string elementType)
        {
            var quoted = QuotedLiteral.Match(sqlLiteral);
            if (!quoted.Success)
                return null;

            var text = quoted.Groups["value"].Value.Replace("''", "'").Trim();
            if (text.Length < 2 || text[0] != '{' || text[text.Length - 1] != '}')
                return null;

            var body = text.Substring(1, text.Length - 2);
            if (body.Trim().Length == 0)
                return string.Format("Array.Empty<{0}>()", elementType);

            if (body.IndexOfAny(new[] { '{', '}', '\\' }) >= 0)
                return null;

            var elements = new List<string>();
            var n = 0;
            while (n <= body.Length)
            {
                while (n < body.Length && char.IsWhiteSpace(body[n]))
                    ++n;

                string element;
                var isQuoted = n < body.Length && body[n] == '"';
                if (isQuoted)
                {
                    var close = body.IndexOf('"', n + 1);
                    if (close < 0)
                        return null;

                    element = body.Substring(n + 1, close - n - 1);
                    n = close + 1;
                    while (n < body.Length && char.IsWhiteSpace(body[n]))
                        ++n;
                }
                else
                {
                    var comma = body.IndexOf(',', n);
                    var end = comma < 0 ? body.Length : comma;
                    element = body.Substring(n, end - n).Trim();
                    if (element.Length == 0 || element.Equals("NULL", StringComparison.OrdinalIgnoreCase))
                        return null;
                    n = end;
                }

                var csharp = ArrayElementToCSharp(element, elementType.TrimEnd('?'), isQuoted);
                if (csharp == null)
                    return null;
                elements.Add(csharp);

                if (n >= body.Length)
                    break;
                if (body[n] != ',')
                    return null;
                ++n;
            }

            return string.Format("new {0}[] {{ {1} }}", elementType, string.Join(", ", elements));
        }

        private static string ArrayElementToCSharp(string element, string elementType, bool isQuoted)
        {
            switch (elementType.ToLowerInvariant())
            {
                case "string":
                    return "\"" + CSharpString.Escape(element) + "\"";

                case "int":
                case "long":
                case "short":
                    return Regex.IsMatch(element, @"^[+-]?\d+$") ? element : null;

                case "decimal":
                    return NumericLiteral.IsMatch(element) ? element + "m" : null;

                case "double":
                    return NumericLiteral.IsMatch(element) ? element : null;

                case "float":
                    return NumericLiteral.IsMatch(element) ? element + "f" : null;

                case "bool":
                    switch (element.ToLowerInvariant())
                    {
                        case "t": case "true": case "y": case "yes": case "on": case "1":
                            return "true";
                        case "f": case "false": case "n": case "no": case "off": case "0":
                            return "false";
                        default:
                            return null;
                    }

                default:
                    return null;
            }
        }

        /// <summary>
        ///     True when the first character is a bracket closed by the last one, ignoring brackets inside quotes.
        /// </summary>
        private static bool IsEnclosedInOneBracketPair(string value)
        {
            if (value[0] != '(' || value[value.Length - 1] != ')')
                return false;

            var depth = 0;
            var inQuotes = false;
            for (var n = 0; n < value.Length; ++n)
            {
                var c = value[n];
                if (c == '\'')
                    inQuotes = !inQuotes;
                else if (!inQuotes && c == '(')
                    ++depth;
                else if (!inQuotes && c == ')' && --depth == 0 && n < value.Length - 1)
                    return false;
            }

            return depth == 0;
        }

        public static string ToDisplayName(string str)
        {
            if (string.IsNullOrEmpty(str))
                return string.Empty;

            var sb = new StringBuilder(30);
            str = Regex.Replace(str, @"[^\p{L}\p{Nd}]", " "); // Anything that is not a letter or digit, convert to a space
            str = Regex.Replace(str, @"(\p{Lu})(\p{Lu})(\p{Ll})|(\p{Ll})(\p{Lu})", "$1$4 $2$3$5"); // Add space between case changes
            
            var hasUpperCased = false;
            var lastChar = '\0';
            foreach (var original in str.Trim())
            {
                var c = original;
                if (lastChar == '\0')
                {
                    c = char.ToUpperInvariant(original);
                }
                else
                {
                    var isLetter = char.IsLetter(original);
                    var isDigit = char.IsDigit(original);
                    var isWhiteSpace = !isLetter && !isDigit;

                    // Is this char is different to last time
                    var isDifferent = false;
                    if (isLetter && !char.IsLetter(lastChar))
                        isDifferent = true;
                    else if (isDigit && !char.IsDigit(lastChar))
                        isDifferent = true;
                    else if (char.IsUpper(original) && !char.IsUpper(lastChar))
                        isDifferent = true;

                    if (isDifferent || isWhiteSpace)
                        sb.Append(' '); // Add a space

                    if (hasUpperCased && isLetter)
                        c = char.ToLowerInvariant(original);
                }
                lastChar = original;
                if (!hasUpperCased && char.IsUpper(c))
                    hasUpperCased = true;
                sb.Append(c);
            }
            str = sb.ToString();
            str = Regex.Replace(str, @"\s+", " ").Trim(); // Multiple white space to one space
            str = Regex.Replace(str, @"\bid\b", "ID"); //  Make ID word uppercase
            return str;
        }

        public string WrapIfNullable()
        {
            if (!IsColumnNullable())
                return PropertyType;

            return string.Format(Settings.NullableShortHand ? "{0}?" : "System.Nullable<{0}>", PropertyType);
        }
    }
}