USE ReconDB;
GO

CREATE OR ALTER PROCEDURE dbo.usp_SaveReconciliationEntry
    @MessageId NVARCHAR(100),
    @CorrelationId NVARCHAR(100),
    @Payload NVARCHAR(MAX),
    @ReceivedAtUtc DATETIME2(3),
    @ResultStatus NVARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    /*
      Deadlock-friendly design:
      1. Short transaction boundary
      2. Narrow lookup on unique key
      3. UPDLOCK + HOLDLOCK prevents concurrent duplicate insert
    */

    IF EXISTS
    (
        SELECT 1
        FROM dbo.ReconciliationEntries WITH
        (
            UPDLOCK,
            HOLDLOCK,
            INDEX(UX_ReconciliationEntries_MessageId)
        )
        WHERE MessageId = @MessageId
    )
    BEGIN
        SET @ResultStatus = 'DUPLICATE';
        RETURN;
    END

    INSERT INTO dbo.ReconciliationEntries
    (
        MessageId,
        CorrelationId,
        Payload,
        Status,
        ReceivedAtUtc,
        CreatedAtUtc
    )
    VALUES
    (
        @MessageId,
        @CorrelationId,
        @Payload,
        'PROCESSED',
        @ReceivedAtUtc,
        SYSUTCDATETIME()
    );

    SET @ResultStatus = 'PROCESSED';
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_SimulateDeadlock
AS
BEGIN
    THROW 1205, 'Simulated deadlock victim for retry test', 1;
END
GO