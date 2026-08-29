# Telecom Recharge Platform

A small, complete .NET 8 backend project that simulates an Indian retail/POS prepaid recharge platform.

It covers the interview assessment: C#, ASP.NET Core, SQL Server/T-SQL, REST APIs, third-party integration, idempotency, concurrency, timeout recovery, logging, authentication, CSV bulk import, voucher/card lifecycle, tests and IIS deployment.

## 1. Architecture

```text
POS / Postman / Swagger
          |
          v
   Recharge.Api :5100
          |
          +---- SQL Server: TelecomRechargeDb
          |
          +---- HTTP ----> Provider.MockApi :5101
          |
          +---- Background reconciliation worker
```

The SQL transaction is never kept open while waiting for the provider. The database work is committed first, then the external HTTP call is made. If the provider times out, the transaction becomes `PENDING` and is checked later using the provider status API.

## 2. Projects

- `src/Recharge.Api` - main POS/recharge API.
- `src/Provider.MockApi` - fake telecom provider used for deterministic testing.
- `tests/Recharge.Api.Tests` - unit tests for validation and provider simulation.
- `sql` - database, procedures and evaluation queries.
- `postman` - ready-to-import API collection.
- `docs/10k_cards.csv` - 10,000-card import file.
- `docs/interview-answers.md` - short explanations for the main design decisions.
- `scripts` - simple local setup and concurrency scripts.

## 3. Provider test rules

| Amount | Provider behaviour |
|---:|---|
| 100 | SUCCESS |
| 200 | FAILED |
| 300 | Wait 15 seconds, then SUCCESS. Main API timeout is 5 seconds, so it becomes PENDING and is later reconciled. |
| 400 | Store SUCCESS first, then delay response for 10 seconds. This simulates a processed recharge with a lost/late response. |
| 500 | HTTP 500 |
| Other positive amounts | SUCCESS |

Provider calls are idempotent by `ReferenceId` inside the mock provider too.

## 4. Prerequisites

- Windows 10/11
- .NET 8 SDK
- SQL Server Developer/Express or another SQL Server instance
- SQL Server Management Studio (SSMS)
- VS Code or Visual Studio 2022
- Postman (optional)

## 5. First run

Open this folder in VS Code and run:

```powershell
dotnet restore
dotnet build
dotnet test
```

If these succeed, create the database.

### SQL Server

Open SSMS and run these files in order:

```text
sql/01_database.sql
sql/02_procedures.sql
```

The default connection string is:

```text
Server=localhost;Database=TelecomRechargeDb;Trusted_Connection=True;TrustServerCertificate=True;
```

If your SQL Server is `localhost\SQLEXPRESS`, change `appsettings.json` to:

```text
Server=localhost\SQLEXPRESS;Database=TelecomRechargeDb;Trusted_Connection=True;TrustServerCertificate=True;
```

## 6. Start the APIs

Terminal 1:

```powershell
dotnet run --project .\src\Provider.MockApi
```

Provider:

```text
http://localhost:5101
http://localhost:5101/swagger
```

Terminal 2:

```powershell
dotnet run --project .\src\Recharge.Api
```

Main API:

```text
http://localhost:5100
http://localhost:5100/swagger
```

Health checks:

```text
GET http://localhost:5100/health
GET http://localhost:5101/health
```

## 7. Authentication

The main API uses a test API key:

```text
X-API-Key: change-me-pos-api-key
```

The mock provider uses:

```text
X-API-Key: change-me-provider-key
```

These are demo values only. Do not commit production secrets. For a real environment use environment variables, IIS configuration or a secret store.

## 8. Recharge examples

### SUCCESS

```http
POST http://localhost:5100/api/recharge
X-API-Key: change-me-pos-api-key
Content-Type: application/json
```

```json
{
  "transactionId": "TXN100001",
  "mobileNumber": "9876543210",
  "operator": "Airtel",
  "amount": 100
}
```

### FAILED

Use amount `200`.

### TIMEOUT / PENDING

Use amount `300`.

The expected flow is:

```text
NEW -> PROCESSING -> PENDING -> SUCCESS
```

The system does not blindly retry the recharge after a timeout.

### Lost response

Use amount `400`. The provider stores the successful result before delaying its response. The main API can recover the final result through reconciliation.

### Provider error

Use amount `500`.

## 9. Duplicate protection

`RechargeTransactions.TransactionId` has a unique constraint.

The stored procedure attempts the insert inside a short SQL transaction. If two requests arrive at the same time, SQL Server allows only one insert. The losing request reads the already-created transaction and returns it.

Therefore the external provider is called only by the request that successfully created the transaction.

Run:

```powershell
.\scripts\test-concurrency.ps1
```

Then verify:

```sql
SELECT r.TransactionId, COUNT_BIG(pr.Id) AS ProviderRequestCount
FROM dbo.RechargeTransactions r
LEFT JOIN dbo.ProviderRequests pr ON pr.TransactionId = r.Id
WHERE r.TransactionId = 'TXN900001'
GROUP BY r.TransactionId;
```

Expected provider request count: `1`.

## 10. Card / voucher CSV import

Endpoint:

```text
POST /api/cards/import
```

Multipart form field:

```text
file = CSV file
```

The importer validates:

- required columns
- operator
- denomination
- expiry date
- duplicate card number in the file
- duplicate serial number in the file
- duplicate card/serial already in SQL Server
- duplicate upload of the exact same file using SHA-256

Valid records are staged with `SqlBulkCopy` and processed set-wise in SQL Server. This avoids one INSERT round-trip per card.

Test with:

```text
docs/sample_cards.csv
```

Then demonstrate the large-file requirement with:

```text
docs/10k_cards.csv
```

The sample contains exactly 10,000 data rows.

## 11. Card lifecycle

```text
AVAILABLE -> RESERVED -> USED
                   |
                   +-> AVAILABLE when recharge fails

AVAILABLE -> EXPIRED

AVAILABLE -> BLOCKED (administrative state)
```

Two simultaneous attempts to reserve the same card are protected by SQL Server using `UPDLOCK, HOLDLOCK` and unique constraints. Only one request can reserve the card.

Run:

```powershell
.\scripts\test-card-concurrency.ps1
```

## 12. SQL design

Required tables are included:

- `TelecomOperators`
- `RechargeTransactions`
- `ProviderRequests`
- `ProviderResponses`
- `TransactionStatusHistory`
- `RechargeCards`
- `CardImportBatches`
- `CardImportFailures`
- `CardImportStaging`
- `CardRedemptions`

Important constraints/indexes include:

- unique transaction ID
- unique card number
- unique serial number
- unique import file hash
- foreign keys
- status and amount checks
- pending/status index
- provider reference index
- mobile/date index
- card inventory indexes

Amounts use `DECIMAL(18,2)`, never `FLOAT`.

## 13. SQL evaluation queries

Run:

```text
sql/03_queries.sql
```

It includes:

- successful transactions today
- failed transactions today
- pending transactions
- recharge total by operator
- duplicate mobile recharges
- top 10 mobile numbers by recharge amount
- transactions between two dates
- available cards by operator
- available cards by denomination
- used cards
- expired cards
- cards by import batch
- duplicate card numbers
- available card count by operator/denomination
- cards used between dates
- recharge concurrency verification
- card concurrency verification

## 14. Why no long SQL transaction around the provider call?

A database transaction is useful for the short atomic operation that creates or updates our own data. It should not remain open while an external HTTP request can take seconds or fail.

Keeping SQL locks open during a provider call would increase blocking, reduce throughput and make failures harder to recover. Instead:

```text
Short DB transaction
      |
      +-- create NEW transaction and commit
      |
      +-- mark PROCESSING and commit
      |
      +-- call provider outside SQL transaction
      |
      +-- SUCCESS / FAILED / PENDING in another short DB operation
```

## 15. Error handling

Handled cases include:

- invalid mobile number
- invalid amount
- unsupported operator
- duplicate transaction
- database exception
- provider timeout
- provider HTTP 500
- invalid provider response
- provider authentication failure
- invalid/duplicate CSV rows
- unavailable/expired voucher card

Clients receive useful HTTP status codes and JSON messages. Internal exception details are logged with a trace ID instead of being exposed.

## 16. Logging

Important events are logged:

- incoming transaction
- transaction creation
- provider request/response
- timeout
- provider error
- status changes
- reconciliation
- card import
- card reservation

Passwords and secrets are not logged.

## 17. Postman

Import:

```text
postman/TelecomRecharge.postman_collection.json
```

It contains requests for:

- successful Airtel recharge
- successful Jio recharge
- failed recharge
- provider timeout
- lost response
- provider HTTP 500
- duplicate request
- invalid mobile
- invalid authentication
- status enquiry
- CSV import
- card redemption

## 18. IIS deployment

1. Install the .NET 8 ASP.NET Core Hosting Bundle on the IIS server.
2. Publish the main API:

```powershell
dotnet publish .\src\Recharge.Api\Recharge.Api.csproj -c Release -o .\publish\Recharge.Api
```

3. In IIS create an application pool using `No Managed Code`.
4. Create an IIS site pointing to the published folder.
5. Configure the HTTP binding and port.
6. Configure the production connection string/API keys outside source control.
7. Start the site.
8. Check `/health`.
9. Check Windows Event Viewer/IIS logs and application logs when troubleshooting.

For the mock provider, publish it separately and run it on the internal test server/port.

## 19. GitHub

Do not commit `bin`, `obj`, `.vs` or real secrets. The repository already contains a `.gitignore` and GitHub Actions workflow.

From the project folder:

```powershell
git init
git add .
git commit -m "Initial telecom recharge platform"
git branch -M main
git remote add origin https://github.com/YOUR-USERNAME/telecom-recharge-platform.git
git push -u origin main
```

After pushing, GitHub Actions runs:

```text
dotnet restore
dotnet build
dotnet test
```

Share the GitHub repository URL with the interviewer.

## 20. Interview demo order

Use this short demonstration:

1. Show the architecture in this README.
2. Show Swagger.
3. Run a successful ₹100 recharge.
4. Show the SQL transaction and status history.
5. Repeat the same transaction and show idempotency.
6. Run the concurrent transaction script and show exactly one provider request.
7. Run ₹300 and show `PENDING`.
8. Wait for reconciliation and show `SUCCESS`.
9. Import `10k_cards.csv`.
10. Run two card redemption requests and show only one card is consumed.
11. Show the SQL constraints/indexes.
12. Explain why the provider call is outside the SQL transaction.

## 21. Important production improvements

If this were moving from an interview demo to a real production system, the next improvements would include a real authentication/authorization provider, secret management, distributed idempotency strategy where needed, durable message/outbox processing, provider retry policy with strict idempotency, metrics/tracing, rate limiting, audit retention, health/readiness checks and automated integration tests against a disposable SQL Server instance.
