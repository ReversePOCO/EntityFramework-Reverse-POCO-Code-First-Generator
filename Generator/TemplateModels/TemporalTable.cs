namespace Efrpg.TemplateModels
{
    public class TemporalTable
    {
        public string TableName { get; set; }
        public string HistoryTableName { get; set; }
        public string HistorySchemaName { get; set; }
        public string PeriodStartProperty { get; set; }
        public string PeriodStartColumn { get; set; }
        public string PeriodEndProperty { get; set; }
        public string PeriodEndColumn { get; set; }
    }
}
