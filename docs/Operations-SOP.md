# CEMS — Deployment Standard Operating Procedure

| Stage | Operator action | Required handoff information |
| --- | --- | --- |
| Approve | Confirm change, reviewer and target (`main` commit) | Commit SHA, CI run URL, artifact SHA-256 |
| Preflight | Confirm Azure SQL target (`cemsdb`), migration history, App Service settings, backup point | Server/database name (no credentials), `__EFMigrationsHistory` rows |
| Change | Apply the reviewed idempotent migration script with the SQL admin (Query editor); deploy the CI-tested ZIP (GitHub Actions or `az webapp deploy`) | Script artifact name, deployment run URL |
| Verify | `/Events` returns 200; sign in as Organizer/Participant/Administrator; create/publish/register/cancel; data persists after restart | Smoke test results, screenshots with fictional data |
| Respond | On failure: keep DB, redeploy previous artifact, or restore DB to a new database; escalate | Trigger, decision, evidence |

## Production Administrator bootstrap (no passwords in configuration)

1. Deploy the application with `ASPNETCORE_ENVIRONMENT=Production`.
2. Register the intended Administrator and Organizer accounts through `/Account/Register` (the person types their own password).
3. In App Service → Environment variables, set `Bootstrap__AdministratorEmails` and/or `Bootstrap__OrganizerEmails`
   (comma-separated emails of **already registered** accounts) and restart.
4. On startup the app ensures the roles exist and grants them idempotently to those existing accounts only.
   It never creates accounts or reads passwords. Remove the settings after the first successful sign-in.

## Release artifact

CI uploads `cems-release-<sha>` (ZIP + `.sha256`) and `cems-migration-<sha>` (idempotent SQL). Verify the digest with
`sha256sum -c cems-release.zip.sha256` (Linux) or `certutil -hashfile cems-release.zip SHA256` (Windows) before deploying.
