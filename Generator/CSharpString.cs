namespace Efrpg
{
    /// <summary>
    ///     Escapes text from the database for the C# string literal it is about to be written into. A quoted identifier or
    ///     a row of data can hold any character, including the quote that would end the literal.
    /// </summary>
    public static class CSharpString
    {
        /// <summary>
        ///     For between the quotes of an ordinary literal.
        /// </summary>
        public static string Escape(string value)
        {
            // C# also ends a line at the last three, and a literal cannot run over the end of one
            return value?.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n")
                .Replace("\u0085", "\\u0085").Replace("\u2028", "\\u2028").Replace("\u2029", "\\u2029");
        }

        /// <summary>
        ///     For between the quotes of a verbatim literal, where a quote is the only character that needs it.
        /// </summary>
        public static string EscapeVerbatim(string value)
        {
            return value?.Replace("\"", "\"\"");
        }
    }
}
