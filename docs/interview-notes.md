# Interview notes

## 45-second introduction

I built Office Helpdesk around a small-office support workflow. Employees report an issue and follow the ticket; technicians claim it, discuss the work, and record the fix. Employees can reopen a ticket if the problem returns. I used ASP.NET Core controllers, Identity cookies, EF Core with PostgreSQL, and Angular. I focused on API ownership checks, concurrent updates, and keeping each status change and its history in one transaction.

## Five-minute walkthrough

1. Use the demo account chooser to sign in as Employee A and report a printer issue. Show the default priority, required fields, ticket reference, and persistence after refresh.
2. Switch to Technician A, find the ticket, and claim it. Explain that the API enforces authorization even when a client makes a direct request.
3. Add a comment and resolve the ticket with a note describing the fix and verification.
4. Sign back in as Employee A, review the resolution, and reopen the same ticket with a reason. The prior technician assignment and resolution remain in history.
5. Show the activity history, responsive layout, and current [verification evidence](verification.md). The shared demo uses synthetic accounts and data.

The demo chooser fetches the configured password and account list from `GET /api/auth/demo-access` at runtime. Credential disclosure is disabled by default and should be enabled only for synthetic public-demo accounts. The frontend contains no bundled password.

## Decisions to explain

**Why a monolith and feature folders?** One small office and one team do not need distributed services. Controllers and ticket rules stay together, and a single deployment keeps cookie authentication same-origin.

**Why cookies instead of browser-stored bearer tokens?** Identity provides password hashing and cookie authentication. HttpOnly keeps the authentication cookie out of JavaScript. Since browsers send cookies automatically, CSRF protection is required for writes, including login and logout.

**How is ticket ownership enforced?** Every employee list, detail, and mutation query includes the authenticated user ID. The client cannot choose the creator. An employee cannot discover another employee's ticket through the API.

**How are competing claims handled?** Each ticket has a version used as an EF concurrency token. One update succeeds; a stale or incompatible update returns 409. The losing transaction rolls back its activity.

**Why do comments update the version too?** Comments update the ticket timestamp and activity. One version mechanism avoids lost updates between workflow actions and conversation writes. After a conflict, the UI retains the draft and asks the user to review current ticket state.

**What makes history reliable?** Ticket mutation, version increment, comment when present, and activity are saved in one transaction. PostgreSQL integration tests inject a failure and verify rollback.

**What survives an application restart?** PostgreSQL stores tickets, accounts, and Data Protection keys. A stable application name lets a new process validate an existing cookie. Seeding creates missing accounts without replacing passwords or visitor tickets.

**How was it tested?** API integration tests use actual Identity cookies and an isolated PostgreSQL Testcontainer. Frontend tests cover auth, role-aware actions, conflict draft retention, navigation, and safe text rendering. Browser checks cover the two-role workflow, stale-tab conflicts, mobile layouts, and keyboard use. State only checks shown as passed in the current verification report; remote CI and public hosting results remain unconfirmed until run.

## Limits and follow-up

This is a shared synthetic-data portfolio demo, not an institutional production helpdesk. It excludes account administration, attachments, notifications, SLA automation, inventory, and multi-tenancy. Conversations load with ticket detail; a larger service would need conversation pagination, abuse controls, operational monitoring, and retention/backup policies shaped with its users.

Practice question: How would you add ticket reassignment without losing the audit trail? Explain role authorization, state rules, a versioned transaction, history, and tests before proposing infrastructure.
