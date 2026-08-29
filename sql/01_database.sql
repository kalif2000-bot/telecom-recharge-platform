IF DB_ID('TelecomRechargeDb') IS NULL CREATE DATABASE TelecomRechargeDb;
GO
USE TelecomRechargeDb;
GO

IF OBJECT_ID('dbo.CardRedemptions','U') IS NOT NULL DROP TABLE dbo.CardRedemptions;
IF OBJECT_ID('dbo.RechargeCards','U') IS NOT NULL DROP TABLE dbo.RechargeCards;
IF OBJECT_ID('dbo.CardImportStaging','U') IS NOT NULL DROP TABLE dbo.CardImportStaging;
IF OBJECT_ID('dbo.CardImportFailures','U') IS NOT NULL DROP TABLE dbo.CardImportFailures;
IF OBJECT_ID('dbo.CardImportBatches','U') IS NOT NULL DROP TABLE dbo.CardImportBatches;
IF OBJECT_ID('dbo.TransactionStatusHistory','U') IS NOT NULL DROP TABLE dbo.TransactionStatusHistory;
IF OBJECT_ID('dbo.ProviderResponses','U') IS NOT NULL DROP TABLE dbo.ProviderResponses;
IF OBJECT_ID('dbo.ProviderRequests','U') IS NOT NULL DROP TABLE dbo.ProviderRequests;
IF OBJECT_ID('dbo.RechargeTransactions','U') IS NOT NULL DROP TABLE dbo.RechargeTransactions;
IF OBJECT_ID('dbo.TelecomOperators','U') IS NOT NULL DROP TABLE dbo.TelecomOperators;
GO

CREATE TABLE dbo.TelecomOperators
(
    Id INT IDENTITY(1,1) CONSTRAINT PK_TelecomOperators PRIMARY KEY,
    Name VARCHAR(20) NOT NULL CONSTRAINT UQ_TelecomOperators_Name UNIQUE,
    IsActive BIT NOT NULL CONSTRAINT DF_TelecomOperators_IsActive DEFAULT 1
);

CREATE TABLE dbo.RechargeTransactions
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_RechargeTransactions PRIMARY KEY,
    TransactionId VARCHAR(50) NOT NULL CONSTRAINT UQ_RechargeTransactions_TransactionId UNIQUE,
    MobileNumber VARCHAR(10) NOT NULL,
    OperatorId INT NOT NULL,
    Amount DECIMAL(18,2) NOT NULL,
    Status VARCHAR(20) NOT NULL,
    ProviderReference VARCHAR(100) NULL,
    CreatedDate DATETIME2(3) NOT NULL CONSTRAINT DF_RechargeTransactions_CreatedDate DEFAULT SYSUTCDATETIME(),
    UpdatedDate DATETIME2(3) NOT NULL CONSTRAINT DF_RechargeTransactions_UpdatedDate DEFAULT SYSUTCDATETIME(),
    ErrorMessage VARCHAR(500) NULL,
    CONSTRAINT FK_RechargeTransactions_Operator FOREIGN KEY (OperatorId) REFERENCES dbo.TelecomOperators(Id),
    CONSTRAINT CK_RechargeTransactions_Amount CHECK (Amount > 0),
    CONSTRAINT CK_RechargeTransactions_Status CHECK (Status IN ('NEW','PROCESSING','SUCCESS','FAILED','PENDING'))
);
CREATE INDEX IX_RechargeTransactions_StatusUpdated ON dbo.RechargeTransactions(Status, UpdatedDate);
CREATE INDEX IX_RechargeTransactions_ProviderReference ON dbo.RechargeTransactions(ProviderReference) WHERE ProviderReference IS NOT NULL;
CREATE INDEX IX_RechargeTransactions_MobileCreated ON dbo.RechargeTransactions(MobileNumber, CreatedDate);

CREATE TABLE dbo.ProviderRequests
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_ProviderRequests PRIMARY KEY,
    TransactionId BIGINT NOT NULL,
    ReferenceId VARCHAR(50) NOT NULL,
    RequestPayload NVARCHAR(MAX) NOT NULL,
    RequestedDate DATETIME2(3) NOT NULL CONSTRAINT DF_ProviderRequests_Date DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_ProviderRequests_Transaction FOREIGN KEY(TransactionId) REFERENCES dbo.RechargeTransactions(Id)
);
CREATE INDEX IX_ProviderRequests_Transaction ON dbo.ProviderRequests(TransactionId);

CREATE TABLE dbo.ProviderResponses
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_ProviderResponses PRIMARY KEY,
    TransactionId BIGINT NOT NULL,
    ProviderReference VARCHAR(100) NULL,
    Status VARCHAR(20) NOT NULL,
    Message VARCHAR(500) NULL,
    ResponseDate DATETIME2(3) NOT NULL CONSTRAINT DF_ProviderResponses_Date DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_ProviderResponses_Transaction FOREIGN KEY(TransactionId) REFERENCES dbo.RechargeTransactions(Id)
);
CREATE INDEX IX_ProviderResponses_Transaction ON dbo.ProviderResponses(TransactionId, ResponseDate);

CREATE TABLE dbo.TransactionStatusHistory
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_TransactionStatusHistory PRIMARY KEY,
    TransactionId BIGINT NOT NULL,
    OldStatus VARCHAR(20) NULL,
    NewStatus VARCHAR(20) NOT NULL,
    ChangedDate DATETIME2(3) NOT NULL CONSTRAINT DF_StatusHistory_Date DEFAULT SYSUTCDATETIME(),
    Reason VARCHAR(500) NULL,
    CONSTRAINT FK_StatusHistory_Transaction FOREIGN KEY(TransactionId) REFERENCES dbo.RechargeTransactions(Id)
);
CREATE INDEX IX_StatusHistory_TransactionDate ON dbo.TransactionStatusHistory(TransactionId, ChangedDate);

CREATE TABLE dbo.CardImportBatches
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_CardImportBatches PRIMARY KEY,
    BatchId UNIQUEIDENTIFIER NOT NULL CONSTRAINT UQ_CardImportBatches_BatchId UNIQUE,
    FileName VARCHAR(260) NOT NULL,
    FileHash CHAR(64) NOT NULL CONSTRAINT UQ_CardImportBatches_FileHash UNIQUE,
    TotalRows INT NOT NULL,
    SuccessfulRows INT NOT NULL CONSTRAINT DF_CardImportBatches_Successful DEFAULT 0,
    FailedRows INT NOT NULL CONSTRAINT DF_CardImportBatches_Failed DEFAULT 0,
    ImportedBy VARCHAR(100) NOT NULL,
    ImportedDate DATETIME2(3) NOT NULL CONSTRAINT DF_CardImportBatches_Date DEFAULT SYSUTCDATETIME(),
    Status VARCHAR(20) NOT NULL
);

CREATE TABLE dbo.CardImportFailures
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_CardImportFailures PRIMARY KEY,
    BatchId UNIQUEIDENTIFIER NOT NULL,
    RowNumber INT NOT NULL,
    Reason VARCHAR(500) NOT NULL,
    CONSTRAINT FK_CardImportFailures_Batch FOREIGN KEY(BatchId) REFERENCES dbo.CardImportBatches(BatchId)
);
CREATE INDEX IX_CardImportFailures_Batch ON dbo.CardImportFailures(BatchId, RowNumber);

CREATE TABLE dbo.CardImportStaging
(
    BatchId UNIQUEIDENTIFIER NOT NULL,
    RowNumber INT NOT NULL,
    CardNumber VARCHAR(30) NOT NULL,
    SerialNumber VARCHAR(50) NOT NULL,
    Operator VARCHAR(20) NOT NULL,
    Denomination DECIMAL(18,2) NOT NULL,
    ExpiryDate DATE NOT NULL
);
CREATE INDEX IX_CardImportStaging_BatchRow ON dbo.CardImportStaging(BatchId, RowNumber);

CREATE TABLE dbo.RechargeCards
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_RechargeCards PRIMARY KEY,
    CardNumber VARCHAR(30) NOT NULL CONSTRAINT UQ_RechargeCards_CardNumber UNIQUE,
    SerialNumber VARCHAR(50) NOT NULL CONSTRAINT UQ_RechargeCards_SerialNumber UNIQUE,
    OperatorId INT NOT NULL,
    Denomination DECIMAL(18,2) NOT NULL,
    Status VARCHAR(20) NOT NULL CONSTRAINT DF_RechargeCards_Status DEFAULT 'AVAILABLE',
    ExpiryDate DATE NOT NULL,
    ImportedDate DATETIME2(3) NOT NULL CONSTRAINT DF_RechargeCards_ImportedDate DEFAULT SYSUTCDATETIME(),
    BatchId UNIQUEIDENTIFIER NOT NULL,
    ReservedTransactionId VARCHAR(50) NULL,
    UsedTransactionId BIGINT NULL,
    UsedDate DATETIME2(3) NULL,
    CONSTRAINT FK_RechargeCards_Operator FOREIGN KEY(OperatorId) REFERENCES dbo.TelecomOperators(Id),
    CONSTRAINT FK_RechargeCards_Batch FOREIGN KEY(BatchId) REFERENCES dbo.CardImportBatches(BatchId),
    CONSTRAINT FK_RechargeCards_UsedTransaction FOREIGN KEY(UsedTransactionId) REFERENCES dbo.RechargeTransactions(Id),
    CONSTRAINT CK_RechargeCards_Status CHECK(Status IN ('AVAILABLE','RESERVED','USED','EXPIRED','BLOCKED')),
    CONSTRAINT CK_RechargeCards_Denomination CHECK(Denomination > 0)
);
CREATE INDEX IX_RechargeCards_Available ON dbo.RechargeCards(OperatorId, Denomination, Status, ExpiryDate);
CREATE INDEX IX_RechargeCards_Batch ON dbo.RechargeCards(BatchId);
CREATE INDEX IX_RechargeCards_ReservedTransaction ON dbo.RechargeCards(ReservedTransactionId) WHERE ReservedTransactionId IS NOT NULL;

CREATE TABLE dbo.CardRedemptions
(
    Id BIGINT IDENTITY(1,1) CONSTRAINT PK_CardRedemptions PRIMARY KEY,
    TransactionId BIGINT NOT NULL CONSTRAINT UQ_CardRedemptions_Transaction UNIQUE,
    CardId BIGINT NOT NULL CONSTRAINT UQ_CardRedemptions_Card UNIQUE,
    CreatedDate DATETIME2(3) NOT NULL CONSTRAINT DF_CardRedemptions_Date DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_CardRedemptions_Transaction FOREIGN KEY(TransactionId) REFERENCES dbo.RechargeTransactions(Id),
    CONSTRAINT FK_CardRedemptions_Card FOREIGN KEY(CardId) REFERENCES dbo.RechargeCards(Id)
);

INSERT dbo.TelecomOperators(Name) VALUES ('Jio'),('Airtel'),('Vi'),('BSNL');
GO
