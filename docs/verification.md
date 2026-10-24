# Verification — 2026-10-24

## Current local run

| Check | Result |
| --- | --- |
| .NET Release build | Passed: zero warnings and errors |
| PostgreSQL API suite with real Identity | Passed: 50 tests, zero skipped |
| Angular production build | Passed without warnings |
| Frontend suite | Passed: 16 tests across six files |
| C# whitespace and frontend Prettier checks | Passed |
| npm audit | No reported vulnerabilities |
| NuGet audit, including transitive packages | No vulnerable packages reported |
| Local Release publish | Passed |
| Docker image build and runtime smoke | Passed; runtime UID 1654 |
| Same-origin SPA, assets, and API fallback | Passed: deep route/font/health 200; unknown API JSON 404 |
| Demo access | Passed: default-disabled, enabled, stale-password, missing-config, no-store, and working account checks |
| Browser workflow | Passed: create → claim → comment → resolve → reopen, then refresh |
| Ownership | Passed: Employee B cannot list or open Employee A's new ticket |
| API restart/retry | Passed: connection error/retry recovered existing session and saved data |
| Responsive UI | Checked: 390×800 phone, 1280×800 desktop, and actual browser panel |
| GitHub Actions | Passed on Ubuntu for commit 88845bc: builds, formatting, 50 API tests, and 16 frontend tests ([run](https://github.com/Akhyarrrrr/office-helpdesk/actions/runs/40047905349)) |
| Public HTTPS demo | Not deployed |

The API suite uses an isolated PostgreSQL Testcontainer and actual Identity cookies, not a substitute authentication handler. It covers input validation, CSRF, role/ownership checks, transactional rollback, concurrent claims, stale versions, idempotent seed, and cookies surviving an application-host restart. These tests do not use the development database.

Browser QA used the shared synthetic accounts and created HD-0005, explicitly labeled Release QA. Both employee roles and Technician A signed in using the new account chooser. The ticket retained its comments, resolution, activity, and technician assignment after reopening and refreshing. Search/empty/reset and return-to-list filter context were checked. Required resolution/reopen notes and keyboard category selection were exercised.

The demo panel showed four configured accounts. Choosing one filled both fields without submitting. The password was read at runtime, never embedded in the frontend. Its long value wrapped without horizontal overflow at 390px. Password values were suppressed from textual QA output and are absent from committed screenshots.

The published app on port 5081 loaded the same ticket/session and survived direct route refresh. Container smoke on port 5082 returned health, deep-link HTML, and demo-access 200 with no-store; the temporary container was stopped. These were local Development checks, not a public HTTPS test.

## Commands

```powershell
.\scripts\dotnet.ps1 build --configuration Release
.\scripts\dotnet.ps1 test --configuration Release --no-build
.\scripts\dotnet.ps1 format whitespace OfficeHelpdesk.slnx --verify-no-changes --no-restore
cd frontend
npm run format:check
npm run build
npm test
npm audit
```

Build/test/audit logs and private browser captures are ignored under `.local/release-qa`. The GitHub workflow runs builds, formatting, and both suites after a push. The approved main push completed, and [run 40047905349](https://github.com/Akhyarrrrr/office-helpdesk/actions/runs/40047905349) independently passed these checks on Ubuntu for commit 88845bc. Dependency audits, browser QA, publish, and Docker smoke above were local checks.

## Review and limits

A separate source review found no actionable P1/P2 issues in the new demo-access, login, configuration, and tests. It did not execute tests itself; the results above were independently run in the parent task.

No formal accessibility certification, screen-reader session, OS-level reduced-motion emulation, or cross-browser matrix was performed. Reduced-motion support remains implemented. Automated audit output is a point-in-time result, not a guarantee against every vulnerability. Public deployment remains a separate approval and verification gate.
