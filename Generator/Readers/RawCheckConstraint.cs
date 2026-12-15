namespace Efrpg.Readers
{
    // A CHECK constraint, with its expression as the database reports it and without the CHECK keyword. The name is empty
    // when the database has none, as for an unnamed SQLite constraint.
    public class RawCheckConstraint
    {
        public readonly string SchemaName;
        public readonly string TableName;
        public readonly string ConstraintName;
        public readonly string Definition;

        public RawCheckConstraint(string schemaName, string tableName, string constraintName, string definition)
        {
            SchemaName     = schemaName;
            TableName      = tableName;
            ConstraintName = constraintName;
            Definition     = definition;
        }
    }
}
