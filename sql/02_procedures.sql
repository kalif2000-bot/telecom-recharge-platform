USE TelecomRechargeDb;
GO

CREATE OR ALTER PROCEDURE dbo.CreateRechargeTransaction
    @TransactionId VARCHAR(50), @MobileNumber VARCHAR(10), @OperatorId INT, @Amount DECIMAL(18,2)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRAN;
        INSERT dbo.RechargeTransactions(TransactionId,MobileNumber,OperatorId,Amount,Status)
        VALUES(@TransactionId,@MobileNumber,@OperatorId,@Amount,'NEW');
        DECLARE @id BIGINT = SCOPE_IDENTITY();
        INSERT dbo.TransactionStatusHistory(TransactionId,OldStatus,NewStatus,Reason)
        VALUES(@id,NULL,'NEW','Transaction created');
        COMMIT;
        SELECT CAST(1 AS BIT) IsNew,r.Id,r.TransactionId,r.MobileNumber,o.Name Operator,r.Amount,r.Status,r.ProviderReference,r.CreatedDate,r.UpdatedDate,r.ErrorMessage
        FROM dbo.RechargeTransactions r JOIN dbo.TelecomOperators o ON o.Id=r.OperatorId WHERE r.Id=@id;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK;
        IF ERROR_NUMBER() IN (2601,2627)
        BEGIN
            SELECT CAST(0 AS BIT) IsNew,r.Id,r.TransactionId,r.MobileNumber,o.Name Operator,r.Amount,r.Status,r.ProviderReference,r.CreatedDate,r.UpdatedDate,r.ErrorMessage
            FROM dbo.RechargeTransactions r JOIN dbo.TelecomOperators o ON o.Id=r.OperatorId WHERE r.TransactionId=@TransactionId;
            RETURN;
        END;
        THROW;
    END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.UpdateRechargeStatus
    @TransactionId VARCHAR(50), @Status VARCHAR(20), @ProviderReference VARCHAR(100)=NULL, @ErrorMessage VARCHAR(500)=NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Status NOT IN ('NEW','PROCESSING','SUCCESS','FAILED','PENDING') THROW 50020,'Invalid status',1;
    BEGIN TRAN;
    DECLARE @id BIGINT, @old VARCHAR(20);
    SELECT @id=Id,@old=Status FROM dbo.RechargeTransactions WITH (UPDLOCK,HOLDLOCK) WHERE TransactionId=@TransactionId;
    IF @id IS NULL THROW 50021,'Transaction not found',1;
    UPDATE dbo.RechargeTransactions
    SET Status=@Status,
        ProviderReference=COALESCE(@ProviderReference,ProviderReference),
        ErrorMessage=@ErrorMessage,
        UpdatedDate=SYSUTCDATETIME()
    WHERE Id=@id;
    IF ISNULL(@old,'')<>@Status
        INSERT dbo.TransactionStatusHistory(TransactionId,OldStatus,NewStatus,Reason)
        VALUES(@id,@old,@Status,@ErrorMessage);
    COMMIT;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetTransactionByTransactionId @TransactionId VARCHAR(50)
AS
SELECT r.TransactionId,r.MobileNumber,o.Name Operator,r.Amount,r.Status,r.ProviderReference,r.CreatedDate,r.UpdatedDate,r.ErrorMessage
FROM dbo.RechargeTransactions r JOIN dbo.TelecomOperators o ON o.Id=r.OperatorId
WHERE r.TransactionId=@TransactionId;
GO

CREATE OR ALTER PROCEDURE dbo.GetTransactionByProviderReference @ProviderReference VARCHAR(100)
AS
SELECT r.TransactionId,r.MobileNumber,o.Name Operator,r.Amount,r.Status,r.ProviderReference,r.CreatedDate,r.UpdatedDate,r.ErrorMessage
FROM dbo.RechargeTransactions r JOIN dbo.TelecomOperators o ON o.Id=r.OperatorId
WHERE r.ProviderReference=@ProviderReference;
GO

CREATE OR ALTER PROCEDURE dbo.InsertProviderRequest @TransactionId VARCHAR(50), @ReferenceId VARCHAR(50), @RequestPayload NVARCHAR(MAX)
AS
INSERT dbo.ProviderRequests(TransactionId,ReferenceId,RequestPayload)
SELECT Id,@ReferenceId,@RequestPayload FROM dbo.RechargeTransactions WHERE TransactionId=@TransactionId;
GO

CREATE OR ALTER PROCEDURE dbo.InsertProviderResponse @TransactionId VARCHAR(50), @ProviderReference VARCHAR(100)=NULL, @Status VARCHAR(20), @Message VARCHAR(500)=NULL
AS
INSERT dbo.ProviderResponses(TransactionId,ProviderReference,Status,Message)
SELECT Id,@ProviderReference,@Status,@Message FROM dbo.RechargeTransactions WHERE TransactionId=@TransactionId;
GO

CREATE OR ALTER PROCEDURE dbo.GetPendingTransactions @BatchSize INT=100
AS
SELECT TOP(@BatchSize) r.TransactionId,r.ProviderReference,r.MobileNumber,o.Name Operator,r.Amount
FROM dbo.RechargeTransactions r JOIN dbo.TelecomOperators o ON o.Id=r.OperatorId
WHERE r.Status='PENDING' ORDER BY r.UpdatedDate ASC;
GO

CREATE OR ALTER PROCEDURE dbo.CreateCardImportBatch
    @BatchId UNIQUEIDENTIFIER,@FileName VARCHAR(260),@TotalRows INT,@FailedRows INT,@ImportedBy VARCHAR(100),@FileHash CHAR(64)
AS
INSERT dbo.CardImportBatches(BatchId,FileName,FileHash,TotalRows,FailedRows,ImportedBy,Status)
VALUES(@BatchId,@FileName,@FileHash,@TotalRows,@FailedRows,@ImportedBy,'PROCESSING');
GO

CREATE OR ALTER PROCEDURE dbo.ProcessCardImportBatch @BatchId UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @duplicates TABLE(RowNumber INT PRIMARY KEY, Reason VARCHAR(500));

    INSERT @duplicates(RowNumber,Reason)
    SELECT s.RowNumber,
        CASE
            WHEN EXISTS(SELECT 1 FROM dbo.RechargeCards c WHERE c.CardNumber=s.CardNumber) THEN 'Duplicate CardNumber'
            WHEN EXISTS(SELECT 1 FROM dbo.RechargeCards c WHERE c.SerialNumber=s.SerialNumber) THEN 'Duplicate SerialNumber'
            ELSE 'Duplicate CardNumber or SerialNumber in file'
        END
    FROM dbo.CardImportStaging s
    WHERE s.BatchId=@BatchId
      AND (
        EXISTS(SELECT 1 FROM dbo.RechargeCards c WHERE c.CardNumber=s.CardNumber)
        OR EXISTS(SELECT 1 FROM dbo.RechargeCards c WHERE c.SerialNumber=s.SerialNumber)
        OR EXISTS(SELECT 1 FROM dbo.CardImportStaging p WHERE p.BatchId=s.BatchId AND p.RowNumber<s.RowNumber AND (p.CardNumber=s.CardNumber OR p.SerialNumber=s.SerialNumber))
      );

    INSERT dbo.RechargeCards(CardNumber,SerialNumber,OperatorId,Denomination,Status,ExpiryDate,BatchId)
    SELECT s.CardNumber,s.SerialNumber,o.Id,s.Denomination,'AVAILABLE',s.ExpiryDate,@BatchId
    FROM dbo.CardImportStaging s
    JOIN dbo.TelecomOperators o ON o.Name=s.Operator AND o.IsActive=1
    WHERE s.BatchId=@BatchId
      AND NOT EXISTS(SELECT 1 FROM @duplicates d WHERE d.RowNumber=s.RowNumber);

    DECLARE @imported INT=@@ROWCOUNT;
    DECLARE @duplicateCount INT=(SELECT COUNT(*) FROM @duplicates);

    INSERT dbo.CardImportFailures(BatchId,RowNumber,Reason)
    SELECT @BatchId,RowNumber,Reason FROM @duplicates;

    DELETE dbo.CardImportStaging WHERE BatchId=@BatchId;
    SELECT @imported ImportedRows,@duplicateCount DuplicateRows;
END
GO

CREATE OR ALTER PROCEDURE dbo.CompleteCardImportBatch @BatchId UNIQUEIDENTIFIER,@Imported INT,@Failed INT
AS
UPDATE dbo.CardImportBatches SET SuccessfulRows=@Imported,FailedRows=@Failed,Status='COMPLETED' WHERE BatchId=@BatchId;
GO

CREATE OR ALTER PROCEDURE dbo.GetCardByNumber @CardNumber VARCHAR(30)
AS
SELECT c.CardNumber,c.SerialNumber,o.Name Operator,c.Denomination,c.Status,c.ExpiryDate
FROM dbo.RechargeCards c JOIN dbo.TelecomOperators o ON o.Id=c.OperatorId
WHERE c.CardNumber=@CardNumber;
GO

CREATE OR ALTER PROCEDURE dbo.ReserveCard @TransactionId VARCHAR(50),@CardNumber VARCHAR(30)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;

    DECLARE @existingCardId BIGINT;
    SELECT @existingCardId=c.Id
    FROM dbo.CardRedemptions cr
    JOIN dbo.RechargeTransactions t ON t.Id=cr.TransactionId
    JOIN dbo.RechargeCards c ON c.Id=cr.CardId
    WHERE t.TransactionId=@TransactionId;

    IF @existingCardId IS NOT NULL
    BEGIN
        SELECT 'ALREADY_RESERVED' Status,'Transaction already has a card reservation' Message,o.Name Operator,c.Denomination
        FROM dbo.RechargeCards c JOIN dbo.TelecomOperators o ON o.Id=c.OperatorId WHERE c.Id=@existingCardId;
        COMMIT;
        RETURN;
    END;

    DECLARE @cardId BIGINT,@op INT,@den DECIMAL(18,2),@status VARCHAR(20),@expiry DATE;
    SELECT @cardId=Id,@op=OperatorId,@den=Denomination,@status=Status,@expiry=ExpiryDate
    FROM dbo.RechargeCards WITH (UPDLOCK,HOLDLOCK) WHERE CardNumber=@CardNumber;

    IF @cardId IS NULL THROW 50010,'Card not found',1;
    IF @status<>'AVAILABLE' THROW 50011,'Card is not available',1;

    IF @expiry<CONVERT(date,SYSUTCDATETIME())
    BEGIN
        UPDATE dbo.RechargeCards SET Status='EXPIRED' WHERE Id=@cardId;
        THROW 50012,'Card expired',1;
    END;

    UPDATE dbo.RechargeCards SET Status='RESERVED',ReservedTransactionId=@TransactionId WHERE Id=@cardId;
    INSERT dbo.CardRedemptions(TransactionId,CardId)
    SELECT t.Id,@cardId FROM dbo.RechargeTransactions t WHERE t.TransactionId=@TransactionId;

    COMMIT;
    SELECT 'RESERVED' Status,'Card reserved' Message,o.Name Operator,@den Denomination
    FROM dbo.TelecomOperators o WHERE o.Id=@op;
END
GO

CREATE OR ALTER PROCEDURE dbo.UseReservedCard @CardNumber VARCHAR(30),@TransactionId VARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE c SET Status='USED',UsedTransactionId=t.Id,ReservedTransactionId=NULL,UsedDate=SYSUTCDATETIME()
    FROM dbo.RechargeCards c JOIN dbo.RechargeTransactions t ON t.TransactionId=@TransactionId
    WHERE c.CardNumber=@CardNumber AND c.Status='RESERVED' AND c.ReservedTransactionId=@TransactionId;
END
GO

CREATE OR ALTER PROCEDURE dbo.ReleaseReservedCard @CardNumber VARCHAR(30),@TransactionId VARCHAR(50)
AS
UPDATE dbo.RechargeCards
SET Status='AVAILABLE',ReservedTransactionId=NULL
WHERE CardNumber=@CardNumber AND Status='RESERVED' AND ReservedTransactionId=@TransactionId;
GO

CREATE OR ALTER PROCEDURE dbo.UseReservedCardForTransaction @TransactionId VARCHAR(50)
AS
UPDATE c SET Status='USED',UsedTransactionId=t.Id,ReservedTransactionId=NULL,UsedDate=SYSUTCDATETIME()
FROM dbo.RechargeCards c JOIN dbo.RechargeTransactions t ON t.TransactionId=@TransactionId
WHERE c.Status='RESERVED' AND c.ReservedTransactionId=@TransactionId;
GO

CREATE OR ALTER PROCEDURE dbo.ReleaseReservedCardForTransaction @TransactionId VARCHAR(50)
AS
UPDATE c SET Status='AVAILABLE',ReservedTransactionId=NULL
FROM dbo.RechargeCards c
WHERE c.Status='RESERVED' AND c.ReservedTransactionId=@TransactionId;
GO
