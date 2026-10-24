# Approved Stage 1 plan

Approved by the owner on 2026-10-23. See `progress.md` for actual completion; a planned feature is not a completed feature.

## Goal and constraints

Build an English small-office helpdesk portfolio with .NET 10 controllers, Identity cookies, EF Core 10, PostgreSQL 17, Angular 22 standalone components, reactive forms, HttpClient, and Angular Material. One backend, organized by feature. No additional state library, public registration, or admin account management.

The UI is light and calm with blue primary actions. Employees select Low, Normal, or High priority; Normal is the default. All data is synthetic and demo accounts are shared.

## Learning gates

1. Verify the SDK, dedicated PostgreSQL, migrations, and builds.
2. Verify login/logout, CSRF, role information, refresh, and application restart persistence. **The owner must try login before ticket implementation continues.**
3. Implement and verify Employee ticket creation, listing, and detail for the printer scenario.

The next product stage begins only after the foundation is verified. Push and deployment require the owner's approval.

## Ticket contract after the login gate

- POST `/api/tickets`: title, description, category, priority; return 201, detail, and Location.
- GET `/api/tickets`: the Employee's own tickets; return items, page, pageSize, totalCount. Page starts at 1, pageSize defaults to 20 and is at most 50. Sort newest first with an ID tiebreaker.
- GET `/api/tickets/{id}`: the Employee's own detail; return 404 for missing or inaccessible tickets.
- Required title and description, excluding whitespace-only values; maximum 120 and 4,000 characters respectively, plain text.
- Categories: Printer, Network, Application Access. Priorities: Low, Normal, High.
- Server determines creator, Open status, and UTC timestamps. Persist the ticket and its Created history entry in one transaction.
- Backend enforces Employee access; Technician access to these endpoints returns 403. Input failures return 400 ProblemDetails.
- Add `/tickets`, `/tickets/new`, and `/tickets/:id` screens with responsive lists, pagination, loading/empty/error/retry states, and guarded navigation.
- Add PostgreSQL integration tests for ownership isolation, role restrictions, validation, server-owned fields, and atomic creation/history. Verify creation/list/detail/refresh in the browser.

## Later stages, intentionally not implemented here

Technician queue, concurrent-safe claim, resolution notes, reopen reasons retaining the original technician, comments, audit display, search, and filters follow the approved staged product plan. State changes and their history must remain atomic; conflicting actions return 409.

Asset inventory, AI, messaging integrations, attachments, automated SLA, multi-tenancy, payments, and admin account management are outside V1.

Deployment preparation will serve Angular from the backend in one container, with Render Free and Neon Free rechecked before deployment. Data Protection keys must remain durable; no production secrets belong in the repository.
