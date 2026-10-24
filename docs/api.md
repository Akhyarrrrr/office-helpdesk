# V1 API contract

All endpoints use JSON. Authentication is an Identity HttpOnly cookie; unsafe methods require X-XSRF-TOKEN from the same-origin XSRF-TOKEN cookie. Bootstrap CSRF before login and refresh it when identity changes. Errors use ProblemDetails. No public registration or admin account management exists.

| Endpoint | Access and result |
| --- | --- |
| GET /api/auth/csrf | Anonymous or signed in; 204 and CSRF cookies |
| POST /api/auth/login | Email/password; session user on success |
| POST /api/auth/logout | Authenticated; clear authentication cookie |
| GET /api/auth/session | Current id, displayName, email, role; 401 if signed out |
| GET /api/auth/demo-access | 204 when credential disclosure is disabled; when explicitly enabled, returns the configured synthetic demo password and account name/email/role list |
| GET /api/tickets | Employees: own tickets; technicians: office queue |
| POST /api/tickets | Employee only; create Open ticket; 201 and Location |
| GET /api/tickets/{id} | Employee owner or any technician; detail |
| POST /api/tickets/{id}/claim | Technician; Open and unassigned; body `{ "version": 1 }` |
| POST /api/tickets/{id}/resolve | Assigned technician; InProgress; body `{ "version": 2, "note": "Describe the fix and verification." }` |
| POST /api/tickets/{id}/reopen | Employee owner; Resolved; body `{ "version": 3, "reason": "Describe why the issue remains." }` |
| POST /api/tickets/{id}/comments | Employee owner or assigned technician; body `{ "version": 4, "body": "A plain-text comment." }` |

Action responses return the updated ticket detail with the next version. Example versions above illustrate the contract; always use the latest detail's actual version. Every mutation updates the version, UpdatedAt, and its activity in one transaction. Comment creation is in that same transaction. Reopen preserves assignment and the previous resolution note/date, with its reason retained in history.

Detail includes id/reference/title/description/category/priority/status, UTC createdAt/updatedAt, createdBy and assignedTo (`id`, `displayName`), version, resolutionNote/resolvedAt, comments (oldest first), and activities (newest first). Unassigned/never-resolved fields are null. Summary list items omit description and conversation/history.

List query parameters:

- page: starts at 1; pageSize: default 20, range 1–50. Stable newest-created-first ordering, then ticket ID.
- search: at most 120 characters; case-insensitive title/description substring or exact numeric/HD reference. Percent, underscore, and backslash are literal search text.
- status: Open, InProgress, Resolved.
- category: Printer, Network, ApplicationAccess.
- priority: Low, Normal, High.
- assignment: All, Unassigned, Mine. Only technicians use this filter; employee queries always retain their ownership scope.

Response: items, page, pageSize, totalCount. Title is required, at most 120 characters. Description, notes, reasons, and comments are required, at most 4,000 characters, excluding whitespace-only input. Priority defaults to Normal. Plain text is never interpreted as HTML.

Status codes: 400 validation/CSRF, 401 signed out, 403 wrong role or not assigned, 404 absent/inaccessible ticket, 409 stale version or incompatible state. A losing concurrent write rolls back its history/comment. Refresh after 409 and review the current state; do not blindly retry a write after a lost connection.

## Demo access response

`GET /api/auth/demo-access` is public only when `DemoAccounts:ExposeCredentials` is explicitly enabled. Disabled responses are empty `204 No Content`; enabled responses are `200 OK`:

```json
{
  "password": "<configured synthetic demo password>",
  "accounts": [
    { "name": "Employee A", "email": "employee.a@example.test", "role": "Employee" },
    { "name": "Employee B", "email": "employee.b@example.test", "role": "Employee" },
    { "name": "Technician A", "email": "technician.a@example.test", "role": "Technician" },
    { "name": "Technician B", "email": "technician.b@example.test", "role": "Technician" }
  ]
}
```

The Angular client fetches this response at runtime to populate the demo account chooser and password field. Credentials are not embedded in source or build output. Enable disclosure only for a public instance containing synthetic demo accounts; never enable it for real user accounts. The seed creates missing accounts and does not replace existing passwords.
