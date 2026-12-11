-- The schema the Settings.UseTemporalTables wiki examples are generated from.
--
-- This file is what the wiki page shows the reader. DocSampleTemporalSchema.xml is the same schema in the shape
-- the efrpg tool would hand over, so the examples can be generated without a database. Keep the two in step.
--
-- Nothing runs this script. It exists to be read.

CREATE TABLE dbo.Department
(
    DepartmentId int          NOT NULL,
    Name         nvarchar(50) NOT NULL,
    ValidFrom    datetime2    GENERATED ALWAYS AS ROW START NOT NULL,
    ValidTo      datetime2    GENERATED ALWAYS AS ROW END NOT NULL,
    PERIOD FOR SYSTEM_TIME (ValidFrom, ValidTo),
    CONSTRAINT PK_Department PRIMARY KEY (DepartmentId)
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = dbo.DepartmentHistory));
