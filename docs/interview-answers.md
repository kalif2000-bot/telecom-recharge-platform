# Interview Talking Points

## Why SQL Server uniqueness?
`TransactionId` has a database unique constraint because the database is the final concurrency authority. A SELECT-then-INSERT check alone has a race condition.

## Why is the provider call outside the SQL transaction?
The provider is an external system and can take seconds or fail. Holding SQL locks during an HTTP call would increase blocking and reduce throughput. The application commits short database operations before and after the provider call.

## What happens on timeout?
The system cannot know whether the provider processed the recharge. It records `PENDING` and later asks the provider's status endpoint. It does not blindly send a second recharge.

## Why PENDING?
`PENDING` represents an uncertain external outcome. Treating an uncertain result as `FAILED` could cause a duplicate financial operation on retry.

## How is card concurrency protected?
`ReserveCard` uses `UPDLOCK,HOLDLOCK` while reading the card row, then changes `AVAILABLE` to `RESERVED` in the same database transaction. A second concurrent request waits and then sees the card is no longer available.

## Why DECIMAL?
Money should use fixed precision and scale. `DECIMAL(18,2)` avoids floating-point representation problems.

## How are 10,000 cards imported efficiently?
The API validates the CSV, writes valid rows to a staging table with `SqlBulkCopy`, and performs duplicate detection/insertion with set-based SQL.

## What happens if one CSV row is invalid?
Valid rows continue to the staging/import path. Invalid rows are recorded in `CardImportFailures` with the row number and reason. The batch keeps an audit record.

## How is a repeated CSV upload handled?
The file is hashed with SHA-256 and the hash has a unique constraint in `CardImportBatches`.

## What would you add for real production?
Real identity/authentication, a secret manager, distributed tracing/metrics, durable messaging/outbox processing, stronger provider retry/idempotency controls, rate limiting, readiness checks and full integration/load tests.
