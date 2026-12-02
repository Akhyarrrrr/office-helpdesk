# Office Helpdesk

A small-office IT helpdesk built with ASP.NET Core 10, Identity, EF Core 10, PostgreSQL 17, Angular 22, and Angular Material.

Employees create and follow their own tickets. Technicians claim tickets, comment, and record a resolution. Employees can reopen a resolved ticket with a reason. The API enforces roles, ownership, CSRF protection, and concurrent-update checks.

## Run locally

Install .NET SDK 10.0.402, Node.js 24, and Docker Desktop with Linux containers.

```powershell
.\scripts\setup.ps1
.\scripts\start-api.ps1
```

In another PowerShell window:

```powershell
cd frontend
npm ci
npm start
```

Open http://localhost:4200. Setup creates the dedicated PostgreSQL container, applies migrations, and seeds missing demo accounts without overwriting existing accounts or tickets. Local configuration is in the ignored `.env`; PostgreSQL data is in `.data/postgres`.

Visitors start a private demo workspace (`POST /api/demo/start`) with seeded people and tickets, and switch between them without a password. Each workspace is deleted 24 hours after its last activity, and starting one is rate limited per IP (`DemoRateLimit:PermitLimit` and `DemoRateLimit:WindowMinutes`, default 10 per 60 minutes). The four accounts in `.local/demo-access.txt` belong to the permanent Sample Office workspace and use the local password from `.env`. All demo data is synthetic. Do not enter personal information or reuse a real password.

## Build and test

```powershell
.\scripts\dotnet.ps1 build --configuration Release
.\scripts\dotnet.ps1 test --configuration Release --no-build
.\scripts\dotnet.ps1 format whitespace OfficeHelpdesk.slnx --verify-no-changes --no-restore
cd frontend
npm run format:check
npm run build
npm test
```

API tests run against a disposable PostgreSQL container (Testcontainers) with real Identity cookies, so Docker must be running. GitHub Actions runs builds, formatting, and both test suites.

## Publish locally

```powershell
.\scripts\publish-local.ps1
.\scripts\start-published.ps1
```

Open http://localhost:5081. ASP.NET Core serves Angular and the API on the same origin. The Dockerfile supports the same topology for hosting. Public deployment has not been performed and requires owner approval.
