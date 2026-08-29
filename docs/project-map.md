# Project Map

- `src/Recharge.Api/Program.cs` - dependency injection, HTTP client, middleware, worker.
- `src/Recharge.Api/Controllers/RechargeController.cs` - recharge, status, card import and card redemption endpoints.
- `src/Recharge.Api/Services/RechargeService.cs` - validation, idempotency flow, provider integration and reconciliation.
- `src/Recharge.Api/Services/CardService.cs` - CSV validation, SHA-256 duplicate file protection, bulk import and card reservation.
- `src/Recharge.Api/Services/ProviderClient.cs` - typed HTTP integration and provider error classification.
- `src/Recharge.Api/Services/ReconciliationWorker.cs` - background reconciliation.
- `src/Recharge.Api/Data/RechargeRepository.cs` - SQL Server access via Dapper.
- `src/Provider.MockApi` - deterministic mock telecom provider.
- `tests/Recharge.Api.Tests` - executable unit tests.
- `sql/01_database.sql` - database/tables/indexes/constraints.
- `sql/02_procedures.sql` - stored procedures.
- `sql/03_queries.sql` - assessment/reporting/concurrency queries.
- `postman` - interview demo collection.
- `docs` - diagrams, 10k sample, test cases and runbooks.
- `scripts` - setup and concurrency demos.
