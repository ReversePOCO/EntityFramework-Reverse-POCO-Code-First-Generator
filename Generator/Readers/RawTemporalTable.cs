namespace Efrpg.Readers
{
    // A SQL Server system-versioned temporal table, with its history table and SYSTEM_TIME period columns.
    public class RawTemporalTable
    {
        public readonly string SchemaName;
        public readonly string TableName;
        public readonly string HistorySchemaName;
        public readonly string HistoryTableName;
        public readonly string PeriodStartColumn;
        public readonly string PeriodEndColumn;

        public RawTemporalTable(string schemaName, string tableName, string historySchemaName, string historyTableName, string periodStartColumn, string periodEndColumn)
        {
            SchemaName        = schemaName;
            TableName         = tableName;
            HistorySchemaName = historySchemaName;
            HistoryTableName  = historyTableName;
            PeriodStartColumn = periodStartColumn;
            PeriodEndColumn   = periodEndColumn;
        }
    }
}
