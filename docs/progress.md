# Project progress

## Foundation — verified 2026-10-23

- Prepared .NET 10, EF Core migrations, a dedicated PostgreSQL 17 database, Angular 22, and Material.
- Implemented Identity cookie authentication, CSRF, role checks, JSON API errors, and PostgreSQL Data Protection storage.
- Implemented employee-owned creation/list/detail with atomic Created activity and pagination.
- The owner personally verified login/refresh, then printer-ticket creation/detail/list/refresh. Both learning checkpoints were accepted before continuing.

## Full V1 — verified 2026-10-23

- Added atomic technician claim, required resolution notes, employee reopen reasons, comments, history, search, filters, and URL pagination/return context.
- Added actual-Identity/PostgreSQL integration coverage for ownership, concurrency, transactions, seed, and persistence.
- Prepared one-container hosting, CI, deployment notes, fictional scenarios, and interview material. No public deployment was performed.

## Editorial interface — accepted 2026-10-24

- Replaced the original dashboard shell with horizontal navigation, a ruled register, Instrument Serif/Sans, and flat case-record layouts.
- Prioritized phone sign-in, corrected the detail DOM reading order, and tightened desktop task density. A separate reviewer scored those three corrections resolved.
- The owner accepted this appearance before requesting demo access and repository preparation.

## Demo access and repository preparation — 2026-10-24

- Added opt-in runtime demo credentials. The endpoint verifies the seed password against allowlisted Identity accounts and expected roles before advertising them, and sends no-store responses. Seed still preserves existing passwords and visitor data.
- Account selection fills email and password without auto-submitting. Optional-request failure has a separate retry and preserves manual input; component teardown cancels the request.
- Centralized the seeded account definitions, formatted C#/TypeScript, refreshed the README and documentation, and added a current screenshot without credentials.
- Removed video links/instructions from active documentation. Video sources and unused Manrope/ICO files are excluded from Git. Physical removal of these obsolete local files was blocked twice by the host policy; they have not been claimed as deleted. Database and local credential files were preserved.
- Final checks: 50 API tests, 16 frontend tests, production builds, format checks, dependency audits, actual two-role workflow/ownership/restart/retry, same-origin publish, and non-root Docker smoke. See [verification](verification.md) for precise evidence and limits.
- Created the approved public repository [Akhyarrrrr/office-helpdesk](https://github.com/Akhyarrrrr/office-helpdesk). The owner separately approved pushing main and running CI.
- Pushed Conventional Commit `88845bc` (`feat: implement office helpdesk portfolio`) as Akhyarrrrr. [GitHub Actions passed](https://github.com/Akhyarrrrr/office-helpdesk/actions/runs/40047905349) on Ubuntu with 50 API tests, 16 frontend tests, builds, and formatting checks. No hosting deployment has been performed.
