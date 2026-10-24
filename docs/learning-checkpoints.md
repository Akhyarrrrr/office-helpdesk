# Learning checkpoints

## Toolchain and database

- The .NET runtime executes a compiled application. The SDK also contains the compiler, project templates, build tools, and test commands.
- EF Core maps C# entities to PostgreSQL tables. A migration is a versioned change to that database structure.
- Run migrations before starting an application that reads its database. The test setup does the same with a disposable database.

## Login flow to explain in an interview

1. Angular requests `/api/auth/csrf`. The backend sets an HttpOnly antiforgery cookie and a JavaScript-readable request-token cookie.
2. Angular HttpClient adds that request token as `X-XSRF-TOKEN` when posting to the same origin.
3. The controller validates the request DTO and CSRF token. Identity verifies the password hash and creates the authentication cookie.
4. The authentication cookie is HttpOnly: JavaScript cannot read it. The browser sends it with later same-origin requests.
5. Angular refreshes CSRF after login because the authenticated identity has changed. The account page reads the user and role from the server response.
6. On refresh, Angular restores the session from `/api/auth/session`. It does not store an authentication token in local storage.
7. Data Protection encrypts and authenticates the cookie. Its keys live in PostgreSQL, so another application process with the same application name can validate the cookie.
8. Logout requires CSRF and clears the browser's authentication cookie.

## Owner's hands-on login checkpoint

Open the local app and the ignored `.local/demo-access.txt` file. Try Employee A, refresh the account page, sign out, then try Technician A and check the role. An incorrect password must keep you signed out with a useful error.

After this checkpoint is confirmed, the next exercise is the printer ticket form. Identity determines the employee ID; the client must never choose who owns a ticket.

## Creating a printer ticket

1. A reactive form keeps field values, validation, and submission state together. Normal is the default priority; category must be chosen explicitly.
2. Angular posts only title, description, category, and priority. Client validation helps the user; the API independently validates every request.
3. The controller reads the employee ID from the authenticated Identity principal. It sets Open and the UTC creation time, regardless of extra fields sent by a client.
4. EF Core tracks the new ticket and Created activity. One SaveChanges call uses a database transaction, so failure rolls back both rows.
5. The response is 201 with a Location header. Angular navigates to that ticket's detail URL. Refresh performs a new API read; the saved data comes from PostgreSQL.
6. Every list/detail query includes the current employee ID. Hiding a navigation link is only a UI convenience; backend role and ownership checks enforce access.

## Owner's printer checkpoint

Sign in as Employee A. Create **Documents are stuck in the office printer queue.** Choose **Printer**, leave priority **Normal**, and describe the synthetic issue. Open its detail, go back to My tickets, then refresh. Confirm that the title, description, category, priority, and Open status remain. Employee B must not see or open Employee A's ticket.

No technician workflow starts until this checkpoint is confirmed.
