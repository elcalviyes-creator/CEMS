# Campus Events Management System (CEMS)

CEMS is a server-rendered ASP.NET Core MVC/Razor application with ASP.NET Core Identity,
EF Core, SQL Server, project-owned CSS, and an xUnit test project (COMP 2052 — Project 1).

**Deployment URL:** https://cems-elian-705bc.azurewebsites.net

## Repository layout

- `CampusEvents.slnx` — solution file
- `src/CampusEvents/` — MVC application (`net10.0`), EF Core migrations in `Migrations/`
- `tests/CampusEvents.Tests/` — relational (SQL Server) and authenticated HTTP tests (xUnit)
- `.github/workflows/cems-ci.yml` — CI quality gate (build, SQL Server tests, Release ZIP + SHA-256, migration script)
- `.github/workflows/cems-deploy-azure.yml` — CD: reruns CI, then deploys the same tested ZIP to Azure App Service via OIDC
- `deploy/` — reviewed idempotent migration script and one-time Azure setup script (Cloud Shell)
- `RTM.MD` — requirements traceability matrix (SRS → implementation → evidence)
- `docs/traceability.md` — per-lesson traceability log
- `docs/Production-Readiness.md`, `docs/Operations-SOP.md`, `docs/Recovery-and-Incident-Response.md` — operational handoff

## Prerequisites

| Tool | Version used by this repository |
| --- | --- |
| .NET SDK | 10.0.x (`TargetFramework` `net10.0`) — check with `dotnet --info` |
| EF Core / `dotnet-ef` | 10.0.13 (local tool manifest in `.config/dotnet-tools.json`) — `dotnet tool restore` |
| SQL Server | SQL Server LocalDB (Windows) or SQL Server 2022 (Docker/CI) |
| Browser | Current Chrome/Edge and Firefox |

## Clone and configure (Development)

```cmd
git clone https://github.com/elcalviyes-creator/CEMS.git
cd CEMS
dotnet tool restore
dotnet restore CampusEvents.slnx
```

Configure secrets with **user secrets** (never commit them). From `src/CampusEvents`:

```cmd
cd src\CampusEvents
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDev;Trusted_Connection=True;MultipleActiveResultSets=true"
dotnet user-secrets set "SeedAccounts:Organizer:Email" "organizer@cems.local"
dotnet user-secrets set "SeedAccounts:Organizer:Password" "<choose-a-dev-password>"
dotnet user-secrets set "SeedAccounts:Administrator:Email" "admin@cems.local"
dotnet user-secrets set "SeedAccounts:Administrator:Password" "<choose-a-dev-password>"
```

Passwords need 8+ characters with an uppercase letter, a lowercase letter and a digit.
Development startup seeds sample Categories/Events and the two classroom accounts; Production never does.

## Database and application

```cmd
cd src\CampusEvents
dotnet ef migrations list
dotnet ef database update
dotnet run --launch-profile https
```

Open the printed URL and choose **Events**. Stop with Ctrl+C and return to the root with `cd ..\..`.

## Automated tests

```cmd
dotnet build CampusEvents.slnx -c Release
dotnet test tests\CampusEvents.Tests\CampusEvents.Tests.csproj -c Release --no-build
```

Tests create **disposable GUID-named databases** on LocalDB. To use another SQL Server, set
`CEMS_TEST_SQLSERVER` to a connection string for that server's `master` database
(never a database with valuable data). CI runs the same suite against a throwaway SQL Server 2022 container.

## Roles, error handling, and quality checks

- Anyone can browse published Events; registering creates a Participant account.
- **Organizer** and **Administrator** are assigned by an Administrator (`/AdminUsers`) or, in Production,
  by the one-time configuration bootstrap described in `docs/Operations-SOP.md`.
- Every protected action enforces server-side authorization and anti-forgery validation.
- Unexpected failures outside Development show the generic shared Error page (HTTP 500, no technical details).
- Login/Register POSTs have a fixed-window rate limit (default 5/min per path and address → HTTP 429),
  configurable through `RateLimiting:AccountPost:PermitLimit` / `WindowSeconds`.
- HTTP logging records only method, path, status and duration (no query strings, headers, cookies or bodies).

## Release and deployment

```cmd
dotnet publish src\CampusEvents\CampusEvents.csproj -c Release -o artifacts\CampusEvents-Release
```

CI (`cems-ci.yml`) produces the tested `cems-release.zip`, its SHA-256 digest and a reviewable
idempotent migration script as workflow artifacts. Deployment to Azure App Service is described in
`docs/Operations-SOP.md`. Production settings (`ASPNETCORE_ENVIRONMENT=Production`,
`ConnectionStrings__DefaultConnection`) live only in App Service configuration.

### Azure deployment (hybrid path)

| Resource | Value |
| --- | --- |
| Resource group | `rg-cems-elian-chilecentral` (region `chilecentral`, allowed by the Azure for Students policy) |
| Web App | `cems-elian-705bc` — Linux, Free F1, .NET 10, HTTPS only |
| Database | Azure SQL `cems-sql-elian-705bc` / `cemsdb` (Basic, 5 DTU — the free offer was not available in the allowed regions) |
| Runtime SQL identity | `cems_runtime` (`db_datareader` + `db_datawriter` only; no schema rights) |
| CI/CD identity | User-assigned identity `id-cems-github`, OIDC federated to `main`, `Website Contributor` on the Web App only |

1. One-time setup: run `deploy/azure-setup.sh` in Azure Cloud Shell (creates the resources, applies the reviewed
   idempotent migration script with the SQL admin, creates the runtime user, sets App Service settings, firewall and OIDC).
2. Every push to `main` runs **CEMS Azure Deploy**: CI (build + SQL Server tests + package) → checksum check →
   OIDC login → ZIP deploy → HTTPS smoke test of `/Events`. A failing test stops the deployment.
3. Schema changes are never applied by the web app or the deploy job; apply the reviewed script from CI first.
