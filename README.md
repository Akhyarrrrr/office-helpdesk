# Office Helpdesk

Office Helpdesk is a small-office IT support app. Employees report and follow issues; technicians claim work, discuss it, record a fix, and the employee can reopen the ticket if the problem returns. The app uses synthetic accounts and shared demo data. Do not enter personal information or reuse a real password.

![Employee ticket workspace with shared synthetic demo data](docs/images/tickets.png)

## Features

- Employee-owned ticket list, creation, comments, and reopen flow.
- Technician queue with search, filters, assignment, comments, and resolution.
- API-enforced role and ownership checks, CSRF-protected Identity cookies, and optimistic concurrency. Competing updates return 409 and roll back their activity.
- Responsive Angular interface with keyboard support and reduced-motion behavior.
- Optional demo access panel that gets the configured synthetic password at runtime. No password is bundled in the frontend.

## Stack

ASP.NET Core 10 controllers, ASP.NET Core Identity, EF Core 10, PostgreSQL 17, Angular 22, Angular Material, and TypeScript. The API serves the built Angular app on the same origin.

## Run locally

Requirements: .NET SDK 10.0.402, Node.js 24, npm, and Docker Desktop with Linux containers.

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

Open http://localhost:4200. Setup starts the project's dedicated PostgreSQL 17 container, applies migrations, seeds only missing demo accounts, and writes local access details to the ignored `.local/demo-access.txt`. Data is stored under the project's ignored `.data/postgres` directory. The demo accounts share their tickets.

Local scripts enable the demo panel by default. Set `EXPOSE_DEMO_CREDENTIALS=false` in `.env` to hide it. Outside those scripts, opt in with `DemoAccounts__ExposeCredentials=true`. The API only advertises allowlisted accounts whose current password and role match the demo configuration. Keep this option off for services containing real accounts.

## Checks

```powershell
.\scripts\dotnet.ps1 build
.\scripts\dotnet.ps1 test
.\scripts\dotnet.ps1 format whitespace OfficeHelpdesk.slnx --verify-no-changes --no-restore
cd frontend
npm ci
npm run format:check
npm run build
npm test
```

API integration tests use actual Identity authentication and an isolated PostgreSQL Testcontainer. Docker must be running. [GitHub Actions passed for the initial release](https://github.com/Akhyarrrrr/office-helpdesk/actions/runs/40047905349): 50 API tests, 16 frontend tests, both production builds, and formatting checks. Current verification status is recorded in [docs/verification.md](docs/verification.md).

## Repository layout

- `backend/`: API, Identity, EF Core model, and migrations.
- `frontend/`: Angular source, styles, and frontend tests.
- `tests/`: PostgreSQL-backed API integration tests.
- `scripts/`: local setup, API start, publish, and smoke-run helpers.
- `docs/`: API contract, deployment notes, product plans, and verification.

## Local published-app smoke check

```powershell
.\scripts\publish-local.ps1
.\scripts\start-published.ps1
```

Open http://localhost:5081 to exercise the built frontend through ASP.NET Core on one origin. This remains a local check.

## Current limits

This is a portfolio demo for one office, not an institutional production helpdesk. It has no account administration, attachments, notifications, SLA automation, inventory, or multi-tenancy. The [public source repository](https://github.com/Akhyarrrrr/office-helpdesk) is available and remote CI has passed. Public hosting has not been deployed and requires separate owner approval. The service uses synthetic shared data; any public demo must use synthetic accounts and explicitly enable demo credential disclosure.

See [docs/api.md](docs/api.md), [docs/deployment.md](docs/deployment.md), [docs/interview-notes.md](docs/interview-notes.md), [DESIGN.md](DESIGN.md), and [docs/progress.md](docs/progress.md).
