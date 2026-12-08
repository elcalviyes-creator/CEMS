# CEMS — Recovery Runbook and Security Incident Playbook

## Runbook: HTTP 500 / lost SQL connection / migration mismatch / catalog unavailable

1. **Non-destructive checks:** App Service → Overview (running?), Log stream / Diagnose and solve problems;
   confirm deployed commit (Deployment Center); confirm `ConnectionStrings__DefaultConnection` targets `cemsdb` (do not display the value).
2. **Database:** Azure SQL → Overview (paused? free-limit exhausted?), Networking (App Service outbound IPs allowed?),
   Query editor: `SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;` vs `src/CampusEvents/Migrations`.
3. **Fix:** missing migration → apply reviewed idempotent script; firewall → add current outbound IPs; bad release → redeploy previous artifact.
4. **Restore (authorized only):** Azure SQL → Restore (point in time) to a **new** database `cemsdb-restore`; verify Events,
   Registrations, AspNetUsers/AspNetUserRoles, Categories and `__EFMigrationsHistory`; switch the connection string only after approval.
   Restored data is sensitive.

## Playbook: Administrator self-grants Organizer and reads a foreign roster

1. **Detect:** security events `OrganizerGrant` with actor = target; roster access of a foreign Event.
2. **Contain:** remove the Organizer role; lock/reset the Administrator account; rotate the runtime SQL password if credential theft is suspected.
3. **Preserve:** export only bounded security-event lines (IDs, outcome, trace id).
4. **Investigate and escalate:** application owner + privacy owner decide on notification under institutional policy.
5. **Recover and review:** restore correct role memberships; post-incident review of Administrator assignments.

## Tabletop record

| Date | Scenario | Operator | Observation | Next action |
| --- | --- | --- | --- | --- |
| 2026-12-07 | Free Azure SQL auto-paused before demo | Elian | Runbook step 2 identifies paused state; first request resumes it (cold start) | Warm up the site before recording |
