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
