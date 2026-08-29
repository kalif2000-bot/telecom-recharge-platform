USE TelecomRechargeDb;
GO
-- Successful today
SELECT * FROM dbo.RechargeTransactions WHERE Status='SUCCESS' AND CreatedDate>=CONVERT(date,SYSUTCDATETIME());
-- Failed today
SELECT * FROM dbo.RechargeTransactions WHERE Status='FAILED' AND CreatedDate>=CONVERT(date,SYSUTCDATETIME());
-- Pending
SELECT * FROM dbo.RechargeTransactions WHERE Status='PENDING';
-- Total recharge amount by operator
SELECT o.Name,SUM(r.Amount) TotalAmount,COUNT(*) TransactionCount FROM dbo.RechargeTransactions r JOIN dbo.TelecomOperators o ON o.Id=r.OperatorId WHERE r.Status='SUCCESS' GROUP BY o.Name;
-- Duplicate mobile recharges
SELECT MobileNumber,COUNT(*) RechargeCount FROM dbo.RechargeTransactions GROUP BY MobileNumber HAVING COUNT(*)>1;
-- Top 10 mobile numbers by recharge amount
SELECT TOP 10 MobileNumber,SUM(Amount) TotalAmount FROM dbo.RechargeTransactions WHERE Status='SUCCESS' GROUP BY MobileNumber ORDER BY TotalAmount DESC;
-- Between dates (inclusive start, exclusive end)
DECLARE @From DATETIME2='2026-01-01',@To DATETIME2='2026-02-01'; SELECT * FROM dbo.RechargeTransactions WHERE CreatedDate>=@From AND CreatedDate<@To ORDER BY CreatedDate;
-- Cards
SELECT c.*,o.Name Operator FROM dbo.RechargeCards c JOIN dbo.TelecomOperators o ON o.Id=c.OperatorId WHERE c.Status='AVAILABLE' ORDER BY o.Name,c.Denomination;
SELECT c.*,o.Name Operator FROM dbo.RechargeCards c JOIN dbo.TelecomOperators o ON o.Id=c.OperatorId WHERE c.Status='AVAILABLE' AND c.Denomination=100;
SELECT * FROM dbo.RechargeCards WHERE Status='USED';
SELECT * FROM dbo.RechargeCards WHERE Status='EXPIRED' OR (Status='AVAILABLE' AND ExpiryDate<CONVERT(date,SYSUTCDATETIME()));
DECLARE @Batch UNIQUEIDENTIFIER=NULL; SELECT * FROM dbo.RechargeCards WHERE BatchId=@Batch;
SELECT CardNumber,COUNT(*) FROM dbo.RechargeCards GROUP BY CardNumber HAVING COUNT(*)>1;
SELECT o.Name Operator,c.Denomination,COUNT(*) AvailableCount FROM dbo.RechargeCards c JOIN dbo.TelecomOperators o ON o.Id=c.OperatorId WHERE c.Status='AVAILABLE' GROUP BY o.Name,c.Denomination ORDER BY o.Name,c.Denomination;
SELECT * FROM dbo.RechargeCards WHERE Status='USED' AND UsedDate>=@From AND UsedDate<@To;

-- Concurrency verification for TXN900001: must return 1 provider request.
SELECT r.TransactionId,COUNT_BIG(pr.Id) ProviderRequestCount
FROM dbo.RechargeTransactions r LEFT JOIN dbo.ProviderRequests pr ON pr.TransactionId=r.Id
WHERE r.TransactionId='TXN900001' GROUP BY r.TransactionId;

-- Card reservation verification after concurrent redemption.
SELECT CardNumber,Status,ReservedTransactionId,UsedTransactionId
FROM dbo.RechargeCards WHERE CardNumber='987654321001';
GO
