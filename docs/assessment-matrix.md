# Assessment Coverage Matrix

| Requirement | Implementation |
|---|---|
| Main recharge API | `src/Recharge.Api/Controllers/RechargeController.cs` |
| Mock provider API | `src/Provider.MockApi` |
| Jio/Airtel/Vi/BSNL | `TelecomOperators` seed + provider simulator |
| NEW/PROCESSING/SUCCESS/FAILED/PENDING | `RechargeTransactions` + state history |
| Duplicate transaction IDs | SQL UNIQUE constraint + `CreateRechargeTransaction` |
| Simultaneous duplicate requests | Database uniqueness + `scripts/test-concurrency.ps1` |
| Provider request/response audit | `ProviderRequests`, `ProviderResponses` |
| Provider status enquiry | `GET /api/provider/status/{referenceId}` on mock provider |
| Timeout recovery | `PENDING` + `ReconciliationWorker` |
| No long SQL transaction around HTTP | Recharge service state-machine design |
| Stored procedures | `sql/02_procedures.sql` |
| Required SQL reporting | `sql/03_queries.sql` |
| Logging | `ILogger` in API/provider/services |
| Authentication | `X-API-Key` middleware |
| Error handling | validation, provider exceptions, global exception handler |
| IIS deployment | `docs/runbook.md` |
| Postman | `postman/TelecomRecharge.postman_collection.json` |
| CSV import | `POST /api/cards/import` |
| Row validation/failure reasons | `CardService` + `CardImportFailures` |
| Duplicate card/serial protection | application validation + SQL unique constraints |
| Bulk 10,000-card import | `SqlBulkCopy` + `docs/10k_cards.csv` |
| Import batch history | `CardImportBatches` |
| Same CSV twice | SHA-256 `FileHash` unique constraint |
| Card statuses | AVAILABLE/RESERVED/USED/EXPIRED/BLOCKED |
| Card reservation concurrency | `ReserveCard` with `UPDLOCK,HOLDLOCK` |
| Card success/failure lifecycle | `UseReservedCard` / `ReleaseReservedCard` |
| Pending card reconciliation | reconciliation finalizes reserved card by transaction id |
| Architecture diagram | `docs/architecture.mmd` |
| Debugging approach | `docs/debugging-checklist.md` |
| CI | `.github/workflows/ci.yml` |
