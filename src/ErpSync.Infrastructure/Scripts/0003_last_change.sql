CREATE TABLE dbo.last_change
(
    product_code   varchar(20)       NOT NULL,
    warehouse_code varchar(3)        NOT NULL, -- '' for product changes (part of the PK so it can't be NULL)
    occurred_at    datetimeoffset(7) NOT NULL,
    CONSTRAINT PK_last_change PRIMARY KEY (product_code, warehouse_code)
);
