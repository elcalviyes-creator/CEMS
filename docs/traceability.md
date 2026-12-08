# CEMS — SRS Traceability Matrix (working record)

Statuses: `NOT STARTED`, `PARTIAL`, `IMPLEMENTED—UNVERIFIED`, `VERIFIED FOR LESSON SLICE`, `VERIFIED`.

## Lesson 1 — SRS to MVC: First Vertical Slice

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project, `wwwroot/css/site.css`, `tests/CampusEvents.Tests`, Git repository | `dotnet build` and `dotnet test` (1 test) pass in CI | **PARTIAL** | MVC architecture contributes to the broader design constraints |
| SRS §9.2 | `GET /Events` → controller → Razor → HTML | `Index_ReturnsViewWithExpectedTemporaryTitle` passes; HTML response to be observed in the browser | **IMPLEMENTED—UNVERIFIED** | Update to `VERIFIED` after the browser Network check |

## Lesson 2 — Relational Data and the Public Event Catalog

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001, FR-SRH-001 | `EventsController.Index` (Published + upcoming, ordered by start then Id) | `Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` on an isolated SQL Server database | **VERIFIED FOR LESSON SLICE** | Search, filtering and paging arrive in Lesson 3 |
| FR-SRH-008 | `EventsController.Details`, `Details.cshtml`, `EventNotFound.cshtml` | `Details_DraftOrMissing_ReturnsEventNotFoundWith404` | **VERIFIED FOR LESSON SLICE** | Cancelled direct links are added in Lesson 6 |
| BR-EVT-001, BR-EVT-003 | Check constraints `CK_Events_StartBeforeEnd`, `CK_Events_CapacityPositive`; FKs to Category and Organizer | Migration `InitialCemsCatalog` applied by every test database | **PARTIAL** | Form validation arrives in Lesson 5 |
| NFR-SEC-004 | Connection string from User Secrets / environment; never committed | Repository review | **IMPLEMENTED—UNVERIFIED** | |

## Lesson 3 — Search, Filtering, Pagination, and View-Specific Models

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| FR-SRH-001–002 | `EventsController.Index(search, categoryId, page, pageSize)`, `EventSearchViewModel` | Combined text + Category test; filters intersect without widening public eligibility | **VERIFIED FOR LESSON SLICE** | |
| FR-SRH-009 | Allowed page sizes 10/25/50, page normalization, stable StartDateTime-then-Id order | 3 page-size cases, 4 page-normalization cases, zero-result case | **VERIFIED FOR LESSON SLICE** | |
| NFR-USA (feedback) | `ErrorPageViewModel`, `Views/Shared/BadRequest.cshtml` (HTTP 400 with explanation) | 3 invalid-size controller cases + 3 HTTP cases (`EventsHttpTests`) | **VERIFIED FOR LESSON SLICE** | |
| NFR-ACC-001–003 | Labelled GET form, named pagination `<nav>`, responsive CSS | Keyboard and narrow-viewport browser check | **IMPLEMENTED—UNVERIFIED** | Record the browser observation |

## Lesson 4 — Identity, Authentication, Roles, and Protected Access

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-002, FR-ACC-001–004 | `AccountController` Register/Login/Logout, `RegisterViewModel`, `LoginViewModel`, Identity on `ApplicationDbContext` | `AuthenticationHttpTests` (registration, login, generic invalid login, POST-only logout, return URL) | **VERIFIED FOR LESSON SLICE** | |
| FR-ACC-005–007, BR-AUT-001 | `RoleNames`, `IdentitySeedData`, `[Authorize]` on `/Participant`, `AccessDenied` view | Anonymous → Login redirect; authenticated Participant; Organizer-only test controller | **VERIFIED FOR LESSON SLICE** | Seeded Organizer keeps `seed-organizer-001` and its Events |
| NFR-SEC-003 | Antiforgery on Register/Login/Logout POST | Tokenless POST rejected in HTTP tests | **VERIFIED FOR LESSON SLICE** | |
| NFR-SEC-004 | Seed account credentials only in User Secrets | Repository review: no passwords in committed config | **IMPLEMENTED—UNVERIFIED** | |

## Lesson 5 — Organizer Event Forms, Validation, and Ownership

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005, FR-EVT-001–003 | `EventsController.Create`, `EventInputModel`, `Create.cshtml` | `Create_ValidPost_ForcesAuthenticatedOwnerAndDraft` (forged OrganizerId/Status ignored) | **PARTIAL** | Lifecycle arrives in Lesson 6 |
| FR-EVT-005, BR-AUT-002 | `Manage`, `Manage.cshtml` (owner-scoped query) | `Manage_RealRoleAndOwnerScoping_IsEnforced` | **VERIFIED FOR LESSON SLICE** | |
| FR-EVT-004, BR-EVT-001, BR-EVT-003–004 | Data annotations, `IValidatableObject` chronology, Category existence check | `Create_InvalidInput_RedisplaysFormWithoutWrite` (5 cases) | **PARTIAL** | Registration-based capacity floor arrives in Lesson 7 |
| FR-EVT-006, BR-AUT-004 | Draft-only Edit GET/POST with owner + status predicate | `Edit_ForeignOrIneligibleEvent_DoesNotMutate` (3), `Edit_OwnedDraft_ValidAndInvalidPosts_PreserveBoundaries` | **PARTIAL** | Published Edit arrives in Lesson 6 |
| NFR-SEC-003, NFR-REL-001–002 | Antiforgery on POST; validation before mutation | Snapshot comparisons before/after rejected requests | **VERIFIED FOR LESSON SLICE** | |

## Lesson 6 — Event Lifecycle, Business Rules, and Protected Mutations

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005, FR-EVT-007, BR-EVT-002 | `EventsController.Publish` (owned + Draft + start in the future), Manage POST form, injected clock | `Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery`, `Publish_RejectedStatesOrTimes_NeverWrite` (4) | **VERIFIED FOR LESSON SLICE** | Exact start is refused (strict `>`) |
| FR-EVT-008, BR-EVT-005, FR-SRH-001–002, FR-SRH-009 | Inherited Index query | Search/filter/page-size before and after Publish and Cancel | **VERIFIED FOR LESSON SLICE** | |
| FR-EVT-009, BR-EVT-006 | `EventsController.Cancel` | `Cancel_RefusesIneligibleStateOrStart` (4) | **VERIFIED FOR LESSON SLICE** | |
| FR-EVT-010, FR-SRH-008, BR-EVT-007 | Cancelled row kept; Details accepts Published or Cancelled | Cancelled Details HTTP 200 with notice; catalog excludes it | **VERIFIED FOR LESSON SLICE** | Cancelled is terminal |
| FR-EVT-011, BR-EVT-008 | Delete confirmation GET + guarded `DeleteConfirmed` POST | `Delete_ConfirmationGetIsSafe_AndPostDeletesDraft`, `Delete_RefusesPublishedCancelledAndForeign` (3) | **PARTIAL** | Registration-count guard arrives in Lesson 7 |
| FR-EVT-004, FR-EVT-006, BR-EVT-009–010 | Draft/Published Edit; Cancelled refused | `Edit_Published_ValidAndInvalidChanges`, `Edit_CancelledIsRefused` | **PARTIAL** | Capacity floor arrives in Lesson 7 |
| NFR-SEC-001, NFR-SEC-003 | Role + owner guards; POST antiforgery | `LifecyclePosts_RequireRoleAndAntiforgery` (4), `Lifecycle_ForeignOwnerCannotMutate` (2) | **VERIFIED FOR LESSON SLICE** | |

## Lesson 7 — Participant Registration, Capacity, and Reliability

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-003, FR-REG-001–004, BR-REG-001–004 | `Registration` entity, `RegistrationService.TryRegisterAsync` (Published, future, capacity, duplicate), `RegistrationsController.Register` | `RegistrationServiceTests` (incl. two independent contexts competing for the final seat) | **VERIFIED FOR LESSON SLICE** | Event row locked with `UPDLOCK, HOLDLOCK` inside a transaction |
| BR-REG-002 (duplicate) | App check + unique index `(UserId, EventId)` | Duplicate attempt refused; count unchanged | **VERIFIED FOR LESSON SLICE** | Defense in depth |
| UC-004, FR-REG-005–006 | `Registrations/Mine`, cancel own Registration | HTTP tests for own-cancel and released capacity | **VERIFIED FOR LESSON SLICE** | |
| FR-EVT-011, BR-EVT-008 | `DeleteConfirmed` refuses Drafts with current Registrations (locked) | Draft deletion regression with a seeded Registration | **VERIFIED FOR LESSON SLICE** | Closes the Lesson 6 PARTIAL |
| BR-EVT-009 | Published Edit refuses Capacity below current count (locked) | Capacity-floor HTTP test | **VERIFIED FOR LESSON SLICE** | Closes the Lesson 6 PARTIAL |
| FR-SRH-008 (availability) | `EventDetailsViewModel` count + remaining capacity | `Details_PublishedEvent_ProvidesCurrentAvailabilityModel` | **VERIFIED FOR LESSON SLICE** | |

## Lesson 8 — Organizer Oversight and Administrator Workflows

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-006, FR-REG-007, BR-AUT-002 | `EventsController.Registrations` (owner, or dual-role Organizer+Administrator), `OrganizerRegistrationViewModel` | `RegistrationLinks_ReflectIndependentRolesAndOwnerScope` | **VERIFIED FOR LESSON SLICE** | Foreign Organizer-only request → 404 |
| UC-007, FR-ADM-001–002 | `AdminUsersController` grant/remove Organizer | Role-management HTTP test (fresh sessions gain/lose access; ownership unchanged) | **VERIFIED FOR LESSON SLICE** | |
| UC-007, FR-ADM-003–005, BR-CAT | `AdminCategoriesController` Create/Edit/Delete; unique case-insensitive `IX_Categories_Name` (migration `EnforceCategoryNameUniqueness`); FK-guarded delete | Category uniqueness and in-use delete tests | **VERIFIED FOR LESSON SLICE** | |
| UC-008, FR-ADM-006–007 | `AdminController.Events` (all statuses, paged) and cross-owner Cancel | Participant AccessDenied, Admin cancel, missing token 400, ineligible cancels (4) | **VERIFIED FOR LESSON SLICE** | |

## Lesson 9 — Hardening, Regression Testing, and Release Engineering

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| `NFR-SEC-005`, `AC-009` | `HomeController.Error` (HTTP 500, no-store), shared `Error.cshtml` | `UnexpectedFault_ReturnsGeneric500WithoutTechnicalDetails` | **VERIFIED (CI)** | Test-only fault controller; no exception text in browser |
| `OPS-ACCOUNT` | `account-post` fixed-window policy on Login/Register POST; configurable budget | 429 / Retry-After / no user created / recovery / policy scope tests | **VERIFIED (CI)** | `lockoutOnFailure` kept `false` (documented trade-off) |
| `OPS-HTTP-LOG` | Metadata-only `AddHttpLogging` allowlist | `HttpLogging_RecordsMetadataFor200_429_500_AndExcludesSensitiveValues` | **VERIFIED (CI)** | Host sink decision pending deployment |
| `BR-REG`, `NFR-REL-002/003` | `Services/EventWriteLock` used by Register, Edit/Delete, Publish, Organizer Cancel, Admin Cancel, Registration Cancel | Lock-observed interleaving tests (blocking verified via `sys.dm_exec_requests`), both orders | **VERIFIED (CI)** | Selected interleavings, not every schedule |
| `OPS-DATA` | Bounded security events (Organizer grant/remove, Admin cancel) | `OrganizerGrant_LogsBoundedSecurityEvent_…` | **VERIFIED (CI)** | IDs only; actor server-resolved |
| `AC-012` (prep) | `.github/workflows/cems-ci.yml`: build, SQL Server tests, TRX, idempotent migration script, Release ZIP + SHA-256 | CI run evidence in `RTM.MD` | **IMPLEMENTED** | Adapted to ubuntu + SQL Server 2022 container, .NET 10 |
| Production bootstrap | `Data/ProductionBootstrap` (roles + grants to pre-registered accounts by host config) | `ProductionBootstrapTests` (2) | **VERIFIED (CI)** | No passwords in configuration |
| `AC-013` | Final `README.md`, `docs/Production-Readiness.md`, `docs/Operations-SOP.md`, `docs/Recovery-and-Incident-Response.md` | Review | **IMPLEMENTED** | |

## Lesson 10 — Cloud Deployment, DevOps, and Midterm Delivery

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| `AC-012` | Hybrid path: Azure resources via `deploy/azure-setup.sh` (Cloud Shell); `cems-deploy-azure.yml` (CI → checksum → OIDC → ZIP deploy → smoke test) | Deploy run + live checks in `RTM.MD` | See `RTM.MD` | Region `chilecentral` (subscription policy); Basic DB approved because the free offer was unavailable |
| `OPS-PRIV` | `cems_runtime` contained user (reader/writer) | Created by setup script; app uses it | IMPLEMENTED | |
| `NFR-SEC-004` | Production connection string only in App Service settings; OIDC without stored secret | Repository review | VERIFIED | |
