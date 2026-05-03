USE ReconDB;
GO

IF OBJECT_ID('dbo.ReconciliationEntries', 'U') IS NOT NULL
    DROP TABLE dbo.ReconciliationEntries;
GO

CREATE TABLE dbo.ReconciliationEntries
(
    Id BIGINT IDENTITY(1,1) NOT NULL
        CONSTRAINT PK_ReconciliationEntries PRIMARY KEY,

    MessageId NVARCHAR(100) NOT NULL,
    CorrelationId NVARCHAR(100) NOT NULL,
    Payload NVARCHAR(MAX) NOT NULL,

    Status NVARCHAR(30) NOT NULL,
    RetryCount INT NOT NULL
        CONSTRAINT DF_ReconciliationEntries_RetryCount DEFAULT 0,

    ErrorMessage NVARCHAR(MAX) NULL,

    ReceivedAtUtc DATETIME2(3) NOT NULL,
    CreatedAtUtc DATETIME2(3) NOT NULL
        CONSTRAINT DF_ReconciliationEntries_CreatedAtUtc DEFAULT SYSUTCDATETIME(),

    LastUpdatedUtc DATETIME2(3) NULL,

    RowVersion ROWVERSION NOT NULL
);
GO

CREATE UNIQUE INDEX UX_ReconciliationEntries_MessageId
ON dbo.ReconciliationEntries(MessageId);
GO

CREATE INDEX IX_ReconciliationEntries_CorrelationId
ON dbo.ReconciliationEntries(CorrelationId);
GO

CREATE INDEX IX_ReconciliationEntries_Status_CreatedAtUtc
ON dbo.ReconciliationEntries(Status, CreatedAtUtc);
GO

IF OBJECT_ID('dbo.ReconciliationFailures', 'U') IS NOT NULL
    DROP TABLE dbo.ReconciliationFailures;
GO

CREATE TABLE dbo.ReconciliationFailures
(
    Id BIGINT IDENTITY(1,1) NOT NULL
        CONSTRAINT PK_ReconciliationFailures PRIMARY KEY,

    MessageId NVARCHAR(100) NOT NULL,
    CorrelationId NVARCHAR(100) NULL,
    Payload NVARCHAR(MAX) NULL,
    ErrorMessage NVARCHAR(MAX) NOT NULL,

    FailedAtUtc DATETIME2(3) NOT NULL
        CONSTRAINT DF_ReconciliationFailures_FailedAtUtc DEFAULT SYSUTCDATETIME()
);
GO