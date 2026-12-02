# Office Helpdesk

- Follow the user's global instructions. Communicate in Indonesian; code and documentation use English.
- This is a learning portfolio: .NET 10 controllers, EF Core 10, PostgreSQL 17, Angular 22, and Angular Material.
- V1 is implemented. Keep changes within the small-office helpdesk scope.
- Use a dedicated helpdesk database. Never access or modify Gilir containers or databases.
- Never commit credentials, local database files, Data Protection keys, or browser storage.
- Push and deployment require the user's approval.
- Process documentation is not part of this repository. Plans live in the ignored `.local/` folder.
- Backend integration tests use PostgreSQL (Testcontainers) and actual Identity authentication. CI runs builds, formatting, and all test suites.
