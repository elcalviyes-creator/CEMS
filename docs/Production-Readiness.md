# CEMS — Production Readiness and Operational Control Register

Owner of this record: Elian (application maintainer, Project 1). Course roles (operator, DBA, privacy owner)
are held by the same student for this assignment; institutional owners would replace them in a real campus deployment.

## Operational controls

| Control | Owner | Artifact or host evidence | Status | Next action |
| --- | --- | --- | --- | --- |
| `OPS-ACCOUNT` — abuse prevention and Identity policy | Application maintainer | `AccountPostRateLimitOptions`, `account-post` policy; tests `AccountPosts_ExceedBudget_Return429_…`, `AccountPosts_RecoverAfterWindowReplenishes`, `RateLimitPolicy_AppliesOnlyToAccountLoginAndRegisterPosts` | VERIFIED (local/CI) | Production budget kept at lab default 5/min; revisit with real traffic |
| `OPS-HTTP-LOG` — metadata-only request diagnostics | Application/host operator | `AddHttpLogging` allowlist; test `HttpLogging_RecordsMetadataFor200_429_500_AndExcludesSensitiveValues` | VERIFIED (local/CI); host sink PENDING | App Service: category left at default (Warning) unless diagnosing; no log export |
| `OPS-PRIV` — SQL and privileged identity separation | Deployment/DB owner | Runtime user `cems_runtime` (db_datareader + db_datawriter only); migrations applied once with the SQL admin from Cloud Shell; admin password generated and discarded | IMPLEMENTED (Azure) | Runtime connection only in App Service settings |
| `OPS-SECRETS` — secret, session and proxy protection | Host operator | User secrets (Dev); App Service settings (Prod); HTTPS Only, FTPS disabled, TLS 1.2; OIDC (no client secret / publish profile); no secrets in Git | IMPLEMENTED (Azure) | Data Protection keys persist in App Service `/home` storage |
| `OPS-DATA` — data inventory and security events | Data/privacy owner | Inventory below; test `OrganizerGrant_LogsBoundedSecurityEvent_…` | VERIFIED (local/CI) | Retention policy: course duration only |
| `OPS-SUPPLY` — advisory and artifact audit | Release maintainer | CI Release ZIP + SHA-256; `dotnet list package --vulnerable` | PARTIAL | Record digest of the deployed artifact |
| `OPS-RECOVERY` — backup, SOP, runbook and playbook | DBA/operations owner | `docs/Operations-SOP.md`, `docs/Recovery-and-Incident-Response.md`; Azure SQL automatic backups (PITR) | TABLETOP | RPO/RTO below |

## Data inventory

| Data or association | Used for | Ordinary authorized audience | Exposure and retention decision |
| --- | --- | --- | --- |
| `ApplicationUser.DisplayName` and `Email` | Sign-in, display, roster | Account holder; owning Organizer roster; Administrator account list | Not written to logs or security events; demo accounts deleted after grading |
| Identity role membership | Authorization | Server; Administrators | Changes logged as bounded security events (IDs only) |
| `Event.OrganizerId` | Ownership decisions | Server authorization | Never rendered in public pages |
| `Registration` user–Event row | Capacity, My Registrations, roster | Participant (own); owning Organizer | Current-state only; removed on cancellation |
| Security events | Accountability | Operator | Fields: action, actor id, target type/id, outcome, trace id — no names, emails, passwords, cookies |
| SQL backups / evidence screenshots | Recovery, grading | Operator, instructor | Screenshots use fictional accounts; resource group deleted after grading |

## Security-event schema

```text
occurred_at_utc | actor_user_id | action | target_type | target_id | outcome | request_or_trace_id
```

Implemented events: `OrganizerGrant`, `OrganizerRemove` (AdminUsersController), `AdministratorEventCancel`
(AdminController, including refused outcomes). The actor is always the server-resolved principal.

## Application-time policy

Event times are wall-clock values in the application-local zone (`TimeProvider.GetLocalNow()`).
Decision for the course deployment: campus zone **America/Puerto_Rico (UTC−04, no DST)**; App Service setting
App Service (Linux) setting `TZ=America/Puerto_Rico` makes the host local time match. Tests use a fixed UTC−04 clock.

## Recovery objectives

RPO: Azure SQL automatic backups (point-in-time restore, ~10 min). RTO: 1 hour (redeploy ZIP + restore DB to a new database).
