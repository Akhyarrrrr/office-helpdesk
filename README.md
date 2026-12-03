# Office Helpdesk

[![CI](https://github.com/Akhyarrrrr/office-helpdesk/actions/workflows/ci.yml/badge.svg)](https://github.com/Akhyarrrrr/office-helpdesk/actions/workflows/ci.yml)

A small-office IT helpdesk where you play both sides of one problem: report it as an employee, fix it as a technician, then confirm it as the employee. Built with ASP.NET Core 10, EF Core 10, PostgreSQL 17, and Angular 22.

**Live demo: coming soon**

![The technician board](.github/assets/screenshots/board.png)

![Report, fix, confirm: the full loop](.github/assets/demo.gif)

| | | |
|---|---|---|
| ![Landing](.github/assets/screenshots/landing.png) | ![My requests](.github/assets/screenshots/my-requests.png) | ![Report flow](.github/assets/screenshots/report-flow.png) |
| Landing | My requests | Report flow with quick fixes |
| ![Request view](.github/assets/screenshots/request-view.png) | ![Ticket workspace](.github/assets/screenshots/ticket-workspace.png) | ![Insights](.github/assets/screenshots/insights.png) |
| Request view | Ticket workspace | Insights |

<img src=".github/assets/screenshots/mobile.png" alt="My requests on a 390px phone" width="240">

## Features

**Employee**
- Report a problem in three steps: pick a category, try a quick fix, add details.
- A parcel-style tracker and a chat-style conversation for every request.
- Action banners when it is your turn: answer a question, or confirm the fix (or send it back with a reason).
- In-app notifications and live updates, no refresh needed.

**Technician**
- Kanban board with drag and drop, plus a keyboard and menu equivalent for every move, and a filterable list view.
- Ticket workspace with public replies and internal notes that the reporter never sees.
- Triage (priority, category, assignee), "ask and wait", resolve with a note.
- SLA clock per priority, with at-risk and breached states.
- Insights: open by status, average resolution time, top categories, quick-fix deflections.

**Demo**
- Every visitor gets a private workspace with seeded people and tickets. No sign-up.
- Switch between people in the header, with no password.
- A guided tour ticks off the loop as you do it.
- A workspace is deleted 24 hours after its last activity.

## Engineering highlights

- **Isolated demo workspaces.** Every row belongs to a workspace. EF Core global query filters scope each query, and they fail closed: no workspace in the request means no rows. Integration tests prove one workspace cannot read another.
- **Optimistic concurrency.** Each ticket has a `Version`. A stale write returns 409 and the UI offers a refresh.
- **CSRF protection** on every mutating request, with an antiforgery header on top of SameSite cookies.
- **`TicketWorkflow`**: transitions, role and ownership rules, and SLA math live in one pure class that is unit-tested without HTTP or a database.
- **SLA engine** with pause and resume: time spent waiting on the employee does not count against the target.
- **SignalR live updates.** Events carry only IDs and versions, and clients refetch through the normal API, so authorization stays in one place.
- **Rate limiting** on workspace creation, per IP.
- **Background maintenance service**: auto-closes resolved tickets and deletes expired workspaces. It is idempotent and also runs on startup.

## Architecture

```mermaid
flowchart LR
    SPA["Angular SPA<br/>(Material, CDK)"] -->|"REST + cookie + CSRF"| API["ASP.NET Core API"]
    SPA <-->|"WebSocket"| Hub["SignalR hub"]
    API --> Workflow["TicketWorkflow<br/>(pure rules + SLA)"]
    API --> EF["EF Core<br/>(query filters per workspace)"]
    Hub -.->|"IDs and versions only"| SPA
    API --> Hub
    Maint["Maintenance service<br/>(auto-close, expiry)"] --> EF
    EF --> PG[("PostgreSQL 17")]
```

ASP.NET Core serves the built Angular app and the API from one origin.

```
backend/                 ASP.NET Core API
  Features/              Tickets, Demo, Workspaces, Live (SignalR), Notifications,
                         Insights, QuickFixes, Maintenance, Auth, Health
  Data/                  DbContext, query filters
  Migrations/            EF Core migrations
frontend/                Angular app
  src/app/               Landing, requests, board, ticket workspace, insights, shell
  e2e/                   Playwright end-to-end tests
tests/                   Unit tests and integration tests
scripts/                 Local setup and run scripts
Dockerfile, compose.yaml One-command run
```

## Key decisions

- **Per-visitor workspaces instead of shared demo data.** A public demo that everyone edits gets messy in minutes. A private, self-cleaning workspace lets a visitor break things safely.
- **One origin for the SPA and API.** Cookie auth with SameSite and CSRF stays simple, with no CORS setup.
- **Live events carry IDs, not data.** Clients refetch through the API, so there is one authorization path instead of two.
- **Pure `TicketWorkflow`.** Business rules are testable in milliseconds and the controllers stay thin.
- **No MediatR, CQRS, or repository layer.** Feature folders with controllers are enough at this size.
- **Integration tests on real PostgreSQL with real Identity.** Mocks would not catch query-filter or cookie bugs.

## Testing

| Suite | Tool | Tests |
|---|---|---|
| Unit | xUnit, `TicketWorkflow` and SLA | 40 |
| Integration | xUnit, PostgreSQL in Testcontainers, real Identity cookies | 106 |
| Frontend | Vitest | 65 |
| End-to-end | Playwright (Chromium) against the running app | 4 |

The end-to-end tests cover the full report, triage, resolve, and confirm loop across a role switch (including that the internal note stays hidden from the employee), a quick fix that deflects a ticket, a live update across two browser contexts, and workspace isolation.

```powershell
.\scripts\dotnet.ps1 build -c Release
.\scripts\dotnet.ps1 test -c Release --no-build      # unit + integration (needs Docker)
cd frontend
npm test                                              # Vitest
docker compose --profile app up -d --build --wait     # from the repo root
npm run e2e                                           # Playwright; set E2E_BASE_URL to target another host
```

GitHub Actions runs the build, formatting, unit, integration, and frontend tests, then starts the compose stack and runs the Playwright suite.

## Run locally

### One command

Needs Docker. Create `.env` once (the setup script generates random values; see `.env.example`), then:

```powershell
.\scripts\setup.ps1 -DatabaseOnly    # creates .env and starts PostgreSQL
docker compose --profile app up -d --build --wait
```

Open http://127.0.0.1:8080. A plain `docker compose up` starts only PostgreSQL; the app is behind the `app` profile. Stop it with `docker compose --profile app down` (data stays in `.data/postgres`).

The compose app runs with `ASPNETCORE_ENVIRONMENT=Development`. Production forces `Secure` cookies, which browsers drop on plain `http://localhost`, so sign-in would silently fail. The compose file also raises the per-IP demo rate limit so the end-to-end suite can start many workspaces. Do not copy these two settings to a public deployment.

### Dev mode

Needs .NET SDK 10.0.402, Node.js 24, and Docker.

```powershell
.\scripts\setup.ps1
.\scripts\start-api.ps1
```

In another window:

```powershell
cd frontend
npm ci
npm start
```

Open http://localhost:4200.

## Deploy

The public demo runs as one container on the Render free plan, with a Neon free PostgreSQL database. `render.yaml` describes the service.

1. Create a Neon project, then copy its direct (non-pooled) connection string in the .NET format (`Host=...;Database=...;Username=...;Password=...;SSL Mode=Require`).
2. In Render, create a Blueprint from this repository and paste that string into `ConnectionStrings__Helpdesk`.
3. Deploy. The container applies migrations and seeds the sample accounts on start.

The free service sleeps after 15 minutes without traffic, so the first visit after a quiet period can take about a minute.

## About the data

All demo data is synthetic. Do not enter personal information or reuse a real password.
