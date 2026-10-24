# Remaining V1 implementation

Authorized on 2026-10-23 after the owner confirmed both Stage 1 checkpoints. Continue locally through the remaining V1; do not push or deploy without separate approval.

## Contract and decisions

- Stage 2: both roles read ticket lists/details. Employees remain restricted to their own tickets. Technicians read the office queue; only the assigned technician may resolve/comment, and only the owner may reopen. Employee-only creation remains unchanged.
- Claim changes Open to InProgress and assigns the technician. Resolve requires an assigned technician and a nonblank note. Reopen requires the employee owner, Resolved status, and a nonblank reason; assignment is retained.
- Use a numeric ticket concurrency token starting at 1. Every mutation requires the last read version, increments it, and writes its activity in the same EF Core SaveChanges transaction. Stale versions return JSON 409; losing claims never leave an activity.
- Comments are plain text, required, at most 4,000 characters. The owner and assigned technician can comment in any status. Activities and comments show synthetic actor names and UTC timestamps formatted locally by Angular.
- Stage 3: title/description/reference search, status/category/priority filters, technician assignment (All/Unassigned/Mine), URL-backed pagination. Apply/reset filters explicitly and return to page 1. No implicit ticket auto-refresh that could discard a draft.
- Preserve the light, calm Material design. Role-based ticket navigation, visible ownership/assignment, explicit workflow forms and validation, conflict recovery that retains the user's text, accessible focus/announcements, desktop/mobile layouts.
- Stage 4 locally: full API/browser verification, deployable same-origin container and migration/seed procedure, English README and interview notes, a 2–3 minute demo artifact. Public deployment and real GitHub CI remain approval gates.

Ruling: the owner's instruction to finish the remaining work supersedes the earlier per-feature teaching pauses. Explain milestones and verify each stage without requesting routine permission. Costs if wrong: owner can request a teaching checkpoint at any time.

Ruling: comments on Resolved tickets are allowed, but changing the status still requires the explicit reopen action/reason. This lets participants clarify a fix without silently reopening work.

## Execution ledger

- [x] Stage 2/3 API: failing workflow/security/concurrency/filter tests, schema migration, implementation, green PostgreSQL suite.
- [x] Stage 2/3 UI: role navigation, list controls, detail actions/comments/history; frontend regressions and production build.
- [x] Browser flow: create/claim/comment/resolve/reopen, competing claim/conflict, invalid permissions, filters, refresh/restart, empty/error/loading, desktop/mobile/keyboard.
- [x] Independent final code review, fix findings, final automated checks.
- [x] Deployment preparation, README, interview notes, current screenshots, local handoff. Public push/deploy remain separate approval gates.

Pre-flight: ticket DTOs add assignee/creator display names, version, comments, and activity; update Angular consumers and tests. Stage 1 Technician read-403 tests must change to queue access while retaining create-403. Existing migrations/data and demo accounts must be preserved. All writes keep CSRF validation.

Progress: final 46 API tests and 12 frontend tests passed. UI regressions covered Reset on an unchanged URL and filtered list return after detail/refresh; both first failed, then passed. Browser HD-0003 completed create/comment/claim/stale-claim409/technician-comment/resolve/reopen; the assignee was retained and all history survived refresh. Mobile 390px had no horizontal overflow. Independent final source review reported no actionable findings. Final Docker build and container restart persistence passed. The 150-second narrated walkthrough was rendered and probed as H.264 1080p/30fps with AAC audio. Local deliverables are ready; public hosting and remote CI still require approval.
