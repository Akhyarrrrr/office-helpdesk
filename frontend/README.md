# Office Helpdesk frontend

Angular 22 standalone app using Angular Material, reactive forms, and the same-origin `/api` endpoints. The development server proxies API requests to the local ASP.NET Core service.

## Start

From the repository root, prepare the dedicated PostgreSQL database and demo accounts, then start the API:

```powershell
.\scripts\setup.ps1
.\scripts\start-api.ps1
```

In a second terminal:

```powershell
cd frontend
npm ci
npm start
```

Open http://localhost:4200 and expand Trying the demo? to see the runtime password and choose an account. Local scripts enable this panel by default; set `EXPOSE_DEMO_CREDENTIALS=false` in `.env` to hide it. The ignored `.local/demo-access.txt` also contains the local access details.

## Build and tests

```powershell
npm run format:check
npm run build
npm test
```

Tests run with Vitest. For API integration tests and a full local verification record, see the repository [README](../README.md) and [verification report](../docs/verification.md).

## Source map

- `src/app/auth/`: login, account view, and session handling.
- `src/app/tickets/`: list, ticket creation, detail, and workflow actions.
- `src/styles.scss` and `src/app/`: global design tokens and component styles.
- `public/`: favicon and self-hosted fonts used by the interface.
