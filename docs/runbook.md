# Runbook

## Local

1. Install .NET 8 SDK and SQL Server.
2. Run `sql/01_database.sql` then `sql/02_procedures.sql`.
3. Start provider: `dotnet run --project src/Provider.MockApi`.
4. Start main API: `dotnet run --project src/Recharge.Api`.
5. Open `http://localhost:5100/swagger`.
6. Use `X-API-Key: change-me-pos-api-key`.

## IIS

1. Install IIS on Windows Server.
2. Install the ASP.NET Core Hosting Bundle that supports .NET 8.
3. Publish:

```powershell
dotnet publish .\src\Recharge.Api -c Release -o .\publish\Recharge.Api
```

4. Create an IIS Application Pool with **No Managed Code**.
5. Choose an appropriate application pool identity.
6. Create an IIS site/application pointing to the published folder.
7. Configure HTTP/HTTPS binding, hostname and port.
8. Supply the connection string, API key and provider URL through server/environment configuration.
9. Do not put production secrets into source control.
10. Verify `/health`.
11. Check IIS logs and Windows Event Viewer if startup fails.
12. Configure centralized application logging/monitoring for production.

## Rollback

Keep the previous published folder/version. If a deployment fails, stop the site, restore the previous published version and restart the application pool. Database changes should use versioned migration scripts in a real production pipeline.
