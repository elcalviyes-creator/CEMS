# Campus Events Management System (CEMS)

CEMS is a server-rendered ASP.NET Core MVC/Razor application with ASP.NET Core Identity,
EF Core, SQL Server, project-owned CSS, and an xUnit test project (COMP 2052 — Project 1).

**Deployment URL:** _pending Lesson 10 (Azure App Service)_

## Repository layout

- `CampusEvents.slnx` — solution file
- `src/CampusEvents/` — MVC application (`net10.0`), EF Core migrations in `Migrations/`
- `tests/CampusEvents.Tests/` — relational (SQL Server) and authenticated HTTP tests (xUnit)
- `.github/workflows/cems-ci.yml` — CI quality gate (build, SQL Server tests, Release ZIP + SHA-256, migration script)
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
`docs/Operations-SOP.md` (Lesson 10). Production settings (`ASPNETCORE_ENVIRONMENT=Production`,
`ConnectionStrings__DefaultConnection`) live only in App Service configuration.
