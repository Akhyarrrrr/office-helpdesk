# Deployment runbook

The public GitHub repository and main push were approved and completed. [GitHub Actions passed](https://github.com/Akhyarrrrr/office-helpdesk/actions/runs/40047905349) for commit 88845bc. Hosting/database deployment still requires separate owner approval. Never reuse institutional/Gilir resources.

## Intended topology

One Docker web service on Render Free serves Angular and /api on the same HTTPS origin. Neon Free supplies PostgreSQL. Identity users, tickets, comments, activity, and Data Protection keys live in PostgreSQL; the runtime filesystem contains no durable application data.

The Dockerfile builds Angular with Node 24.18.0 and the API with SDK 10.0.402, then runs ASP.NET Core 10.0.13 as the image's non-root application user. PORT is supplied by the hosting platform. Local container testing can bind only 127.0.0.1.

## Settings

- `ConnectionStrings__Helpdesk`: Npgsql format, e.g. `Host=YOUR_NEON_HOST;Database=YOUR_DATABASE;Username=YOUR_USER;Password=YOUR_PASSWORD;SSL Mode=VerifyFull`. Store the real value in the hosting secret settings only. Use a direct Neon connection for schema migrations; this small single-instance demo can use that same connection for runtime.
- `DemoAccounts__Password`: a dedicated synthetic demo password that meets Identity requirements. Store it in host secret settings; never commit it or reuse a personal password.
- `DemoAccounts__ExposeCredentials=true`: explicitly enables `GET /api/auth/demo-access`, which supplies the configured password and synthetic account list to the UI. Set this only when the service contains synthetic public-demo accounts. Leave it unset or false for real accounts.
- `ASPNETCORE_ENVIRONMENT=Production`: enables Secure authentication/CSRF cookies.
- `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`: only behind Render's reverse proxy, so ASP.NET Core recognizes the original HTTPS scheme after TLS termination. Do not enable unrestricted proxy trust on a directly exposed production host. Set AllowedHosts to the actual service hostname once it exists.
- `APPLY_MIGRATIONS=true`: explicit opt-in to applying the committed EF migrations at startup. No EnsureCreated, database reset, or destructive seed is used. EF Core's migration lock handles competing migration processes.
- `SEED_DEMO=true`: create only missing demo roles/accounts. Existing passwords, names, and visitor tickets remain unchanged.

The prepared render.yaml disables automatic deployment. Its credential exposure flag is explicitly enabled for this synthetic public demo. Confirm the actual Render/Neon workspace and free-plan limits before approving creation. A Blueprint apply is itself a deployment and still needs approval.

## Manual container operations

```powershell
docker build -t office-helpdesk:local .
# Supply credentials through environment/a locally ignored env file; never literal CLI arguments.
docker run --rm --network office-helpdesk_default --env-file .local/container.env office-helpdesk:local --migrate
docker run --rm --network office-helpdesk_default --env-file .local/container.env office-helpdesk:local --seed-demo
```

The env file uses container environment names, not the development .env variable names. Database migration and seed commands exit after completing their work. Normal startup runs the web service. Keep database backups before applying future schema changes; migration Down methods are not a safe data rollback procedure.

## Approved deployment checklist

1. Confirm repository destination, Git identity Akhyarrrrr/ahyar12324@gmail.com, approved push, Render workspace, Neon project, and free-only scope. Never provision paid resources without explicit approval.
2. Configure PostgreSQL TLS and the secret settings. Do not rotate a seeded password by changing the seed setting: existing accounts are intentionally preserved.
3. Apply the approved deployment, inspect migration/seed/health logs, and verify actual HTTPS login/CSRF/logout, both roles, and the full printer workflow.
4. Restart the service and verify the existing cookie and saved ticket still work. Confirm the same database and application name are retained across releases.
5. Confirm GitHub Actions is green for the exact commit being deployed. The initial release passed remote CI; HTTPS deployment still needs its own smoke checks.

## Hosting limits checked on 2026-10-24

[Render Free documentation](https://render.com/docs/free) says a free web service spins down after 15 idle minutes, takes about a minute to wake, and uses an ephemeral filesystem. Its free PostgreSQL databases expire after 30 days, which is why this plan uses Neon instead. Neon Free includes 100 compute hours and 1 GB storage per project and scales to zero after five minutes. These limits suit a portfolio demo; check the [current Render](https://render.com/docs/free) and [Neon plan](https://neon.com/docs/introduction/plans) details before setup. Do not add traffic pings to evade sleeping.

Render bandwidth/build allowances and Neon quotas must be checked against the actual accounts before deployment. No claim of unlimited, production-grade, or always-on hosting is made. The source repository is [Akhyarrrrr/office-helpdesk](https://github.com/Akhyarrrrr/office-helpdesk), public. Remote CI is verified; no public hosting deployment has been performed.

References: [Docker on Render](https://render.com/docs/docker), [ASP.NET Core proxy configuration](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).
