# Debugging Checklist

1. Confirm `/health` is UP.
2. Capture transaction ID and ASP.NET trace ID.
3. Query `RechargeTransactions` for current status.
4. Query `TransactionStatusHistory` for the state transition timeline.
5. Query `ProviderRequests` to confirm whether the provider was called.
6. Query `ProviderResponses` for the provider result.
7. If PENDING, call the provider status endpoint.
8. Check reconciliation worker logs.
9. Check provider HTTP status and timeout settings.
10. Check SQL blocking/deadlocks and connection availability.
11. Check IIS logs/Event Viewer after deployment.
12. Never log passwords, API keys, connection strings or other secrets.
