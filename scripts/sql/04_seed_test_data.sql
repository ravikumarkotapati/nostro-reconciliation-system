USE ReconDB;
GO

DECLARE @Result NVARCHAR(30);

EXEC dbo.usp_SaveReconciliationEntry
    @MessageId = 'SEED-MSG-001',
    @CorrelationId = 'SEED-CORR-001',
    @Payload = '{"account":"123","amount":100.50,"currency":"SGD"}',
    @ReceivedAtUtc = SYSUTCDATETIME(),
    @ResultStatus = @Result OUTPUT;

SELECT @Result AS SeedResult;
GO