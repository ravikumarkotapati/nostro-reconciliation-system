CREATE TABLE ReconciliationEntries (
    Id UNIQUEIDENTIFIER PRIMARY KEY,
    MessageId NVARCHAR(100) NOT NULL UNIQUE,
    CorrelationId NVARCHAR(100),
    Payload NVARCHAR(MAX),
    Status NVARCHAR(20),
    CreatedAt DATETIME DEFAULT GETUTCDATE()
);

CREATE INDEX IX_Recon_MessageId ON ReconciliationEntries(MessageId);
CREATE INDEX IX_Recon_Status ON ReconciliationEntries(Status);