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
