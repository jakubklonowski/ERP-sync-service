CREATE TABLE dbo.inbox
(
    message_id   uniqueidentifier NOT NULL CONSTRAINT PK_inbox PRIMARY KEY,
    processed_at datetime2(3)     NOT NULL CONSTRAINT DF_inbox_processed_at DEFAULT SYSUTCDATETIME()
);
