-- The schema the Settings.GenerateCheckConstraints wiki examples are generated from.
--
-- This file is what the wiki page shows the reader. DocSampleCheckSchema.xml is the same schema in the shape the
-- efrpg tool would hand over, so the examples can be generated without a database. Keep the two in step.
--
-- Nothing runs this script. It exists to be read.

CREATE TABLE dbo.Shipment
(
    ShipmentId int         NOT NULL,
    State      varchar(10) NOT NULL,
    Quantity   int         NOT NULL,
    CONSTRAINT PK_Shipment PRIMARY KEY (ShipmentId),
    CONSTRAINT CK_Shipment_State    CHECK (State IN ('NEW', 'PICKING', 'SHIPPED')),
    CONSTRAINT CK_Shipment_Quantity CHECK (Quantity > 0)
);
