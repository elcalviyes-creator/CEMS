# CEMS — Requirements Traceability Matrix (RTM)

Project 1 capstone (COMP 2052). Every SRS requirement (Lesson 00) is traced to its implementation and to the
evidence that verifies it. Test names refer to `tests/CampusEvents.Tests`. "VERIFIED (CI)" means the named tests
passed in the **CEMS CI** workflow on the evidence commit below; manual and deployed checks are recorded separately.

## Evidence context

| Item | Value |
| --- | --- |
| Repository | https://github.com/elcalviyes-creator/CEMS |
| Evidence commit | `39509f4` (main: Lesson 10 + vulnerable-package update) |
| CI run | CEMS CI #3, manually triggered: https://github.com/elcalviyes-creator/CEMS/actions/runs/48864745203 · CD run (CEMS Azure Deploy #2): https://github.com/elcalviyes-creator/CEMS/actions/runs/48842503701 |
| Test result | 99 discovered / 99 executed / 99 passed / 0 failed (CI); also 99/99 on a local clean clone with LocalDB |
| Test database | Disposable GUID databases on SQL Server 2022 (CI container) / LocalDB (local) |
| Fixed test clock | 2026-04-15 12:00 local (UTC−04) via `FakeTimeProvider` |
| Release artifact SHA-256 | `d5b828f1c284c97dd6618fd4b814ab449a577735998ffb3c5a591def0461e052` (cems-release.zip, commit 39509f4) |
| Deployment URL | https://cems-elian-705bc.azurewebsites.net |

Status legend: **VERIFIED (CI)** automated evidence passed · **VERIFIED (live)** observed on the deployed URL ·
**IMPLEMENTED** present, reviewed · **MANUAL** manual procedure, result recorded in *Live and manual evidence*.

## Requirement → implementation → evidence


### Business rules

| ID | Requirement (summary) | Use case | Implementation | Verification / evidence | Status |
| --- | --- | --- | --- | --- | --- |
| `BR-AUT-001` | Registration management, organizer functions, and administrator functions require an authentica… | All | `[Authorize]` on Registrations/Participant, role attributes on Events management, Admin* | AuthenticationHttpTests.Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl; OrganizerEventHttpTests.Register_RequiresAuthenticationAndAntiforgery | VERIFIED (CI) |
| `BR-AUT-002` | In UC-005 Organizer event-management operations (create, edit, publish, cancel, and draft delet… | All | `EventsController` owner checks after `EventWriteLock`; `Registrations` dual-role read exception | OrganizerEventHttpTests.Lifecycle_ForeignOwnerCannotMutate; OrganizerEventHttpTests.OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced | VERIFIED (CI) |
| `BR-AUT-003` | Administrative functions are available only to users with Administrator access. | All | `[Authorize(Roles = Administrator)]` on Admin, AdminUsers, AdminCategories | OrganizerEventHttpTests.AdminRoutes_RequireAdministrator (4 cases) | VERIFIED (CI) |
| `BR-AUT-004` | Authorization shall be enforced by the server even when the user interface hides or disables an… | All | Server-side role/owner checks independent of rendered links | OrganizerEventHttpTests.Manage_RealRoleAndOwnerScoping_IsEnforced; OrganizerEventHttpTests.LifecyclePosts_RequireRoleAndAntiforgery | VERIFIED (CI) |
| `BR-EVT-001` | An event start date and time shall occur before its end date and time. | UC-005 | `EventInputModel` validation (start < end) | OrganizerEventHttpTests.Create_InvalidInput_RedisplaysFormWithoutWrite | VERIFIED (CI) |
| `BR-EVT-002` | A Draft event may be published only when its start date and time are in the future. | UC-005 | `EventsController`.Publish time check under lock | OrganizerEventHttpTests.Publish_RejectedStatesOrTimes_NeverWrite; HardeningHttpTests.Publish_WaitsForEventLock_AndDecidesOnCommittedStart | VERIFIED (CI) |
| `BR-EVT-003` | Event capacity shall be a whole number greater than zero. | UC-005 | `EventInputModel` `[Range(1, …)]` + DB check | OrganizerEventHttpTests.Create_InvalidInput_RedisplaysFormWithoutWrite | VERIFIED (CI) |
| `BR-EVT-004` | Every event shall reference an existing event category. | UC-005 | FK `Event.CategoryId` + existence validation | OrganizerEventHttpTests.Create_InvalidInput_RedisplaysFormWithoutWrite | VERIFIED (CI) |
| `BR-EVT-005` | Only Published upcoming events are normally shown in public event browsing results. | UC-005 | `EventsController`.Index query (Published && Start > now) | EventsControllerTests.Index_ReturnsPublishedUpcomingEventsInChronologicalOrder | VERIFIED (CI) |
| `BR-EVT-006` | A Published event may be cancelled only before the event starts. | UC-005 | `EventsController`.Cancel, `AdminController.CancelEvent` time check under lock | OrganizerEventHttpTests.Cancel_RefusesIneligibleStateOrStart; OrganizerEventHttpTests.AdminCancel_RejectsInvalidStateAndTime | VERIFIED (CI) |
| `BR-EVT-007` | A Cancelled event shall not return to Published status in the required version of the project. | UC-005 | No Cancelled→Published transition (Publish requires Draft) | OrganizerEventHttpTests.Publish_RejectedStatesOrTimes_NeverWrite | VERIFIED (CI) |
| `BR-EVT-008` | A Draft event may be permanently deleted only when it has no current registrations. | UC-005 | `EventsController`.DeleteConfirmed checks current registrations under lock | OrganizerEventHttpTests.DraftDelete_WithRegistration_IsRefused | VERIFIED (CI) |
| `BR-EVT-009` | An organizer may not change the participant capacity of a Published event to a value lower than… | UC-005 | `EventsController`.Edit capacity ≥ current count under lock | OrganizerEventHttpTests.PublishedCapacity_BelowCurrentCount_IsRejected; OrganizerEventHttpTests.RegisterAndCapacityEdit_CompetingPostsPreserveInvariant | VERIFIED (CI) |
| `BR-EVT-010` | A Cancelled event may no longer be edited or published by its organizer in the required version… | UC-005 | `EventsController`.Edit refuses Cancelled | OrganizerEventHttpTests.Edit_CancelledIsRefused | VERIFIED (CI) |
| `BR-REG-001` | Only authenticated participants may hold event registrations. | UC-003/UC-004 | `RegistrationsController` `[Authorize]`; `Registration.UserId` from server principal | OrganizerEventHttpTests.Register_RequiresAuthenticationAndAntiforgery | VERIFIED (CI) |
| `BR-REG-002` | A participant may hold at most one current registration for a particular event. | UC-003/UC-004 | Unique index (UserId, EventId) + duplicate check in `RegistrationService` | RegistrationServiceTests.SameUser_CannotRegisterTwice | VERIFIED (CI) |
| `BR-REG-003` | The number of current registrations shall not exceed the event capacity. | UC-003/UC-004 | `RegistrationService.TryRegisterAsync` recount under `EventWriteLock` | RegistrationServiceTests.CompetingRequests_ForLastSeat_OnlyOnePersists | VERIFIED (CI) |
| `BR-REG-004` | Registration is permitted only for a Published event that has not started or been cancelled. | UC-003/UC-004 | `RegistrationService` status/time eligibility after lock | RegistrationServiceTests.DraftEvent_IsUnavailable; OrganizerEventHttpTests.Register_DraftPost_ExplainsUnavailability | VERIFIED (CI) |
| `BR-REG-005` | A participant may cancel only the participant's own registration. | UC-003/UC-004 | `RegistrationsController.Cancel` owner-scoped (UserId) under lock | OrganizerEventHttpTests.OwnCancellation_DoesNotDeleteAnotherUsersRegistration | VERIFIED (CI) |
| `BR-REG-006` | Cancelling a registration removes that participant from the event's current registration count. | UC-003/UC-004 | Cancel deletes the current Registration row | HardeningHttpTests.RegistrationCancel_WaitsForEventLock_AndRechecksStart | VERIFIED (CI) |
| `BR-CAT-001` | Category names shall be unique without regard to letter case. | UC-007 | Unique index `IX_Categories_Name` with CI collation (migration EnforceCategoryNameUniqueness) | OrganizerEventHttpTests.Categories_CaseVariantNamesConflict; OrganizerEventHttpTests.CategoryDatabase_UniqueIndexRejectsCaseVariants | VERIFIED (CI) |
| `BR-CAT-002` | A category referenced by one or more events shall not be deleted. | UC-007 | FK Restrict + guarded `AdminCategoriesController` delete | OrganizerEventHttpTests.CategoryDelete_ReferencedRefusedAndUnusedSucceeds | VERIFIED (CI) |

### Functional requirements

| ID | Requirement (summary) | Use case | Implementation | Verification / evidence | Status |
| --- | --- | --- | --- | --- | --- |
| `FR-ACC-001` | Account Registration | UC-002 | `AccountController.Register` (Identity) | AuthenticationHttpTests.DuplicateRegistration_IsRejectedWithoutCreatingSecondAccount | VERIFIED (CI) |
| `FR-ACC-002` | Unique Account Identity | UC-002 | Identity `RequireUniqueEmail` | AuthenticationHttpTests.DuplicateRegistration_IsRejectedWithoutCreatingSecondAccount | VERIFIED (CI) |
| `FR-ACC-003` | Login | UC-002 | `AccountController.Login` (`SignInManager`) | AuthenticationHttpTests.AuthenticatedParticipant_WithIdentityCookie_CanAccessParticipantPage | VERIFIED (CI) |
| `FR-ACC-004` | Invalid Login | UC-002 | Generic "Invalid login attempt." message | AuthenticationHttpTests.UnknownEmail_AndWrongPassword_ShowSameGenericLoginError | VERIFIED (CI) |
| `FR-ACC-005` | Logout | UC-002 | `AccountController.Logout` POST + antiforgery | AuthenticationHttpTests.Logout_RejectsMissingToken_ThenEndsSignedInSession | VERIFIED (CI) |
| `FR-ACC-006` | Protected Operations | UC-002 | `[Authorize]` on protected controllers | AuthenticationHttpTests.Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl | VERIFIED (CI) |
| `FR-ACC-007` | Login Return Flow | UC-002 | Cookie `LoginPath` + local-only `ReturnUrl` | AuthenticationHttpTests.Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl; AuthenticationHttpTests.ExternalReturnUrl_FallsBackToLocalEventsPage | VERIFIED (CI) |
| `FR-SRH-001` | Browse Upcoming Events | UC-001 | `EventsController`.Index, `Views/Events/Index` | EventsControllerTests.Index_ReturnsPublishedUpcomingEventsInChronologicalOrder | VERIFIED (CI) |
| `FR-SRH-002` | Event Ordering | UC-001 | OrderBy StartDateTime, Id | EventsControllerTests.Index_ReturnsPublishedUpcomingEventsInChronologicalOrder | VERIFIED (CI) |
| `FR-SRH-003` | Event Details | UC-001 | `EventsController`.Details | EventsControllerTests.Details_PublishedEvent_ProvidesCurrentAvailabilityModel; EventsControllerTests.Details_DraftOrMissing_ReturnsEventNotFoundWith404 | VERIFIED (CI) |
| `FR-SRH-004` | Event Detail Information | UC-001 | `EventDetailsViewModel`, `Views/Events/Details` | EventsControllerTests.Details_PublishedEvent_ProvidesCurrentAvailabilityModel | VERIFIED (CI) |
| `FR-SRH-005` | Search Events | UC-001 | `EventSearchViewModel` search over title/description/location | EventsControllerTests.Index_SearchAndCategory_ReturnsOnlyMatchingPublicEvents | VERIFIED (CI) |
| `FR-SRH-006` | Filter by Category | UC-001 | Category filter | EventsControllerTests.Index_SearchAndCategory_ReturnsOnlyMatchingPublicEvents | VERIFIED (CI) |
| `FR-SRH-007` | No Results Feedback | UC-001 | Empty-state message in Index view | EventsControllerTests.Index_NoPublicMatches_NormalizesPageAndReturnsEmptyState | VERIFIED (CI) |
| `FR-SRH-008` | Cancelled Event Visibility | UC-001 | Details shows Cancelled Events with status | OrganizerEventHttpTests.Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery | VERIFIED (CI) |
| `FR-SRH-009` | Paginated Event Browsing | UC-001 | Paging 10/25/50, normalization, 400 for unsupported size | EventsControllerTests.Index_Pagination_UsesAllowedSizesAndStablePageBoundaries (3); EventsControllerTests.Index_PageNumber_NormalizesAgainstFilteredMatches (4); EventsControllerTests.Index_UnsupportedPageSize_ReturnsBadRequestViewAnd400; EventsHttpTests.Index_HandlesMalformedQueryThroughHttp (3) | VERIFIED (CI) |
| `FR-EVT-001` | Create Event | UC-005 | `EventsController`.Create (owner = server principal) | OrganizerEventHttpTests.Create_ValidPost_ForcesAuthenticatedOwnerAndDraft | VERIFIED (CI) |
| `FR-EVT-002` | Draft Creation | UC-005 | Create forces `EventStatus.Draft` | OrganizerEventHttpTests.Create_ValidPost_ForcesAuthenticatedOwnerAndDraft | VERIFIED (CI) |
| `FR-EVT-003` | Event Information | UC-005 | `EventInputModel` required fields | OrganizerEventHttpTests.Create_InvalidInput_RedisplaysFormWithoutWrite | VERIFIED (CI) |
| `FR-EVT-004` | Event Validation | UC-005 | ModelState validation, no write on failure | OrganizerEventHttpTests.Create_InvalidInput_RedisplaysFormWithoutWrite; OrganizerEventHttpTests.Edit_OwnedDraft_ValidAndInvalidPosts_PreserveBoundaries | VERIFIED (CI) |
| `FR-EVT-005` | Organizer Event List | UC-005 | `EventsController`.Manage (owner-scoped) | OrganizerEventHttpTests.Manage_RealRoleAndOwnerScoping_IsEnforced | VERIFIED (CI) |
| `FR-EVT-006` | Edit Owned Event | UC-005 | `EventsController`.Edit (Draft/Published, locked) | OrganizerEventHttpTests.Edit_OwnedDraft_ValidAndInvalidPosts_PreserveBoundaries; OrganizerEventHttpTests.Edit_Published_ValidAndInvalidChanges; OrganizerEventHttpTests.Edit_ForeignOrIneligibleEvent_DoesNotMutate | VERIFIED (CI) |
| `FR-EVT-007` | Publish Event | UC-005 | `EventsController`.Publish (locked transaction) | OrganizerEventHttpTests.Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery; HardeningHttpTests.Publish_WaitsForEventLock_AndDecidesOnCommittedStart (2) | VERIFIED (CI) |
| `FR-EVT-008` | Public Availability After Publication | UC-005 | Published upcoming Events appear in public Index | OrganizerEventHttpTests.Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery | VERIFIED (CI) |
| `FR-EVT-009` | Cancel Owned Event | UC-005 | `EventsController`.Cancel (locked transaction) | OrganizerEventHttpTests.Cancel_RefusesIneligibleStateOrStart; HardeningHttpTests.OrganizerCancel_AfterCompetingEditMovesStart_IsRefusedAndEventUnchanged | VERIFIED (CI) |
| `FR-EVT-010` | Cancelled Event State | UC-005 | Status Cancelled, record preserved, shown in Details/Manage | OrganizerEventHttpTests.Cancel_RefusesIneligibleStateOrStart | VERIFIED (CI) |
| `FR-EVT-011` | Delete Draft Event | UC-005 | `EventsController`.Delete/DeleteConfirmed | OrganizerEventHttpTests.Delete_ConfirmationGetIsSafe_AndPostDeletesDraft; OrganizerEventHttpTests.Delete_RefusesPublishedCancelledAndForeign | VERIFIED (CI) |
| `FR-REG-001` | Register for Event | UC-003 | `RegistrationService`, `RegistrationsController.Register` | OrganizerEventHttpTests.Register_ValidPost_PersistsAndConfirms | VERIFIED (CI) |
| `FR-REG-002` | Registration Confirmation | UC-003 | TempData confirmation on Details | OrganizerEventHttpTests.Register_ValidPost_PersistsAndConfirms | VERIFIED (CI) |
| `FR-REG-003` | Prevent Duplicate Registration | UC-003 | Duplicate check + unique index | RegistrationServiceTests.SameUser_CannotRegisterTwice | VERIFIED (CI) |
| `FR-REG-004` | Enforce Event Capacity | UC-003 | Capacity recount under lock | RegistrationServiceTests.CompetingRequests_ForLastSeat_OnlyOnePersists; OrganizerEventHttpTests.RegisterAndCapacityEdit_OrderedWritesPreserveInvariant (2) | VERIFIED (CI) |
| `FR-REG-005` | Registration Eligibility | UC-003 | Eligibility checks in `RegistrationService` | RegistrationServiceTests.DraftEvent_IsUnavailable; OrganizerEventHttpTests.Register_DraftPost_ExplainsUnavailability | VERIFIED (CI) |
| `FR-REG-006` | View My Registrations | UC-004 | `RegistrationsController.Mine` | OrganizerEventHttpTests.Register_ValidPost_PersistsAndConfirms | VERIFIED (CI) |
| `FR-REG-007` | Cancel Own Registration | UC-004 | `RegistrationsController.Cancel` (locked, owner-scoped) | OrganizerEventHttpTests.OwnCancellation_DoesNotDeleteAnotherUsersRegistration; HardeningHttpTests.RegistrationCancel_WaitsForEventLock_AndRechecksStart (2) | VERIFIED (CI) |
| `FR-REG-008` | Release Capacity | UC-004 | Row removal releases the place | HardeningHttpTests.RegistrationCancel_WaitsForEventLock_AndRechecksStart | VERIFIED (CI) |
| `FR-REG-009` | Organizer Registration List | UC-006 | `EventsController`.Registrations (owner or Organizer+Administrator) | OrganizerEventHttpTests.OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced | VERIFIED (CI) |
| `FR-REG-010` | Registration Count | UC-006 | Count/remaining capacity in Details and roster | EventsControllerTests.Details_PublishedEvent_ProvidesCurrentAvailabilityModel; OrganizerEventHttpTests.OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced | VERIFIED (CI) |
| `FR-ADM-001` | Administrative Access | UC-007/UC-008 | Administrator role on Admin areas | OrganizerEventHttpTests.AdminRoutes_RequireAdministrator (4) | VERIFIED (CI) |
| `FR-ADM-002` | Manage Organizer Access | UC-007/UC-008 | `AdminUsersController` Grant/RemoveOrganizer (+ security events) | OrganizerEventHttpTests.OrganizerRole_GrantAndRemoveChangeMembershipOnly; HardeningHttpTests.OrganizerGrant_LogsBoundedSecurityEvent_WithServerResolvedActorAndNoPersonalData | VERIFIED (CI) |
| `FR-ADM-003` | View Event Oversight List | UC-007/UC-008 | `AdminController.Events` (all owners/statuses, 10/25/50) | OrganizerEventHttpTests.AdminCancel_FuturePublishedOtherOwnersEvent_RetainsOrganizerId | VERIFIED (CI) |
| `FR-ADM-004` | Cancel Any Eligible Event | UC-007/UC-008 | `AdminController.CancelEvent` (locked, owner retained) | OrganizerEventHttpTests.AdminCancel_FuturePublishedOtherOwnersEvent_RetainsOrganizerId; OrganizerEventHttpTests.AdminCancel_RejectsInvalidStateAndTime; HardeningHttpTests.AdministratorCancel_WaitsForEventLock_AndRetainsOwner (2) | VERIFIED (CI) |
| `FR-ADM-005` | Create Category | UC-007/UC-008 | `AdminCategoriesController.Create` | OrganizerEventHttpTests.Categories_CaseVariantNamesConflict | VERIFIED (CI) |
| `FR-ADM-006` | Edit Category | UC-007/UC-008 | `AdminCategoriesController.Edit` | OrganizerEventHttpTests.Categories_CaseVariantNamesConflict | VERIFIED (CI) |
| `FR-ADM-007` | Delete Unused Category | UC-007/UC-008 | `AdminCategoriesController.Delete` | OrganizerEventHttpTests.CategoryDelete_ReferencedRefusedAndUnusedSucceeds | VERIFIED (CI) |

### Non-functional requirements

| ID | Requirement (summary) | Use case | Implementation | Verification / evidence | Status |
| --- | --- | --- | --- | --- | --- |
| `NFR-SEC-001` | The system shall enforce authorization on the server for every protected operation. | — | Server authorization on every protected route | OrganizerEventHttpTests.AdminRoutes_RequireAdministrator; OrganizerEventHttpTests.Lifecycle_ForeignOwnerCannotMutate; AuthenticationHttpTests.AuthenticatedParticipant_RoleProtectedProbe_IsDenied | VERIFIED (CI) |
| `NFR-SEC-002` | The system shall use the approved authentication framework for password storage and credential … | — | ASP.NET Core Identity password hashing | AuthenticationHttpTests.UnknownEmail_AndWrongPassword_ShowSameGenericLoginError | VERIFIED (CI) |
| `NFR-SEC-003` | State‑changing form requests shall use the framework's normal protection against cross‑site req… | — | `[ValidateAntiForgeryToken]` on every POST; form tag helpers | OrganizerEventHttpTests.LifecyclePosts_RequireRoleAndAntiforgery; OrganizerEventHttpTests.AdminCancel_MissingAntiforgeryTokenIsRejected; AuthenticationHttpTests.Logout_RejectsMissingToken_ThenEndsSignedInSession | VERIFIED (CI) |
| `NFR-SEC-004` | The application shall not expose secret keys, connection credentials, or production passwords i… | — | User secrets (Dev), App Service settings (Prod), `.gitignore`; Production bootstrap without passwords | Repository review; ProductionBootstrapTests (2) | VERIFIED (review + CI) |
| `NFR-SEC-005` | User-visible unexpected-error responses shall not reveal stack traces, database connection deta… | — | `UseExceptionHandler` + generic `Error.cshtml` (HTTP 500) | HardeningHttpTests.UnexpectedFault_ReturnsGeneric500WithoutTechnicalDetails | VERIFIED (CI) |
| `NFR-PER-001` | With a representative classroom dataset of up to 500 events and 2,000 current registrations, no… | — | Indexed, paged server queries | Manual timing on deployed URL (see Live evidence) | IMPLEMENTED — paged, indexed queries; formal timing at 500/2,000 scale not recorded |
| `NFR-PER-002` | Public Event search, Category filtering, and pagination shall be performed by server-side datab… | — | IQueryable filter/Skip/Take before materialization | EventsControllerTests.Index_Pagination_UsesAllowedSizesAndStablePageBoundaries | VERIFIED (CI) |
| `NFR-USA-001` | Navigation shall clearly indicate the primary actions available to the current user. | — | Role-aware navigation in `_Layout` | OrganizerEventHttpTests.OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced (links) | VERIFIED (CI) |
| `NFR-USA-002` | Forms shall display understandable validation feedback and preserve valid user-entered values w… | — | Validation summaries; values preserved on redisplay | OrganizerEventHttpTests.Create_InvalidInput_RedisplaysFormWithoutWrite | VERIFIED (CI) |
| `NFR-USA-003` | Destructive actions such as cancelling an event or deleting a Draft event shall require an expl… | — | Confirmation forms (Delete page, POST buttons) | OrganizerEventHttpTests.Delete_ConfirmationGetIsSafe_AndPostDeletesDraft | VERIFIED (CI) |
| `NFR-USA-004` | Important operations such as event publication, event registration, registration cancellation, … | — | TempData status/error messages with `role="status"/"alert"` | OrganizerEventHttpTests.Register_ValidPost_PersistsAndConfirms | VERIFIED (CI) |
| `NFR-ACC-001` | Form controls shall have programmatically associated labels or equivalent accessible names. | — | `<label asp-for>` on every input | Markup review + manual keyboard/screen-reader check | VERIFIED (markup review: every visible input/select/textarea has a `<label asp-for>`) |
| `NFR-ACC-002` | Core application workflows, including public Event pagination controls, shall be operable using… | — | Links/buttons for pagination and actions (keyboard operable) | Manual keyboard walkthrough | IMPLEMENTED — native links/buttons/forms only; dedicated keyboard-only walkthrough not recorded |
| `NFR-ACC-003` | Pages shall use meaningful document headings and semantic HTML appropriate to the content, incl… | — | Semantic headings, `<nav>`, `<main>`, tables with headers | Markup review | VERIFIED (markup review: `<header>`, `<nav>`, `<main>`, `<footer>`, one `<h1>` per page) |
| `NFR-REL-001` | Successfully completed create, update, registration, and cancellation operations shall remain r… | — | EF Core SQL Server persistence | All relational tests read state from a fresh context; live refresh/restart check | VERIFIED (CI) |
| `NFR-REL-002` | Validation or authorization failures shall not partially apply the requested data change. | — | Validation before writes; transactions rolled back on refusal | OrganizerEventHttpTests.Publish_RejectedStatesOrTimes_NeverWrite; OrganizerEventHttpTests.Edit_ForeignOrIneligibleEvent_DoesNotMutate | VERIFIED (CI) |
| `NFR-REL-003` | The saved application state shall not contain more current registrations for an event than the … | — | Event-row lock + recount | RegistrationServiceTests.CompetingRequests_ForLastSeat_OnlyOnePersists; OrganizerEventHttpTests.RegisterAndCapacityEdit_CompetingPostsPreserveInvariant | VERIFIED (CI) |
| `NFR-COM-001` | The application shall support the current stable versions used in the course of at least two ma… | — | Standard HTML/CSS, no browser-specific APIs | Manual: Chrome + Firefox (or Edge) | PARTIAL — verified live in a Chromium-based browser; second browser not recorded |
| `NFR-COM-002` | Core pages shall remain usable on common laptop and mobile-width browser viewports without hori… | — | Responsive project CSS | Manual: laptop and ~390 px mobile width | IMPLEMENTED — responsive project CSS; mobile-width check not recorded |

### Acceptance criteria

| ID | Requirement (summary) | Use case | Implementation | Verification / evidence | Status |
| --- | --- | --- | --- | --- | --- |
| `AC-001` | Visitors can browse, search, filter, navigate paginated results while retaining active search/C… | — | UC-001 | Catalog tests above (EventsControllerTests, EventsHttpTests) | VERIFIED (CI) |
| `AC-002` | Users can register, log in, log out, and are prevented from using protected capabilities withou… | — | UC-002 | AuthenticationHttpTests (8 tests) | VERIFIED (CI) |
| `AC-003` | Organizers can create, validate, edit, publish, cancel, and when eligible delete owned events a… | — | UC-005 | OrganizerEventHttpTests lifecycle tests | VERIFIED (CI) |
| `AC-004` | Participants can register for eligible events, view their registrations, and cancel their own r… | — | UC-003, UC-004 | Registration tests (RegistrationServiceTests, OrganizerEventHttpTests) | VERIFIED (CI) |
| `AC-005` | Capacity, duplicate‑registration, event‑status, ownership, and category rules are enforced by t… | — | Constraints + locked transactions | Capacity, duplicate, status, ownership, category tests | VERIFIED (CI) |
| `AC-006` | Organizers can view current registrations for owned events without gaining management access to… | — | UC-006 | OrganizerEventHttpTests.OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced | VERIFIED (CI) |
| `AC-007` | Administrators can manage organizer access, event categories, application-wide Event oversight … | — | UC-007, UC-008 | Admin route, role, category, oversight and cancel tests | VERIFIED (CI) |
| `AC-008` | Application data persists in the relational database and remains available after page refresh a… | — | SQL Server/Azure SQL persistence | Relational tests; live persistence after restart | VERIFIED (CI + live) |
| `AC-009` | Important validation, authentication, authorization, and business‑rule failures produce control… | — | Controlled refusals + generic 500 | HardeningHttpTests.UnexpectedFault_ReturnsGeneric500WithoutTechnicalDetails; refusal tests | VERIFIED (CI) |
| `AC-010` | Automated tests cover a representative set of critical business behaviors, including at least r… | — | `tests/CampusEvents.Tests` | Full suite in CI (see Evidence) | VERIFIED (CI) |
| `AC-011` | The application satisfies the required security, usability, accessibility, reliability, and com… | — | Security/usability/accessibility/reliability/compatibility controls | Automated security/reliability tests + manual checks | VERIFIED (security/reliability automated) · accessibility/compatibility per NFR rows above |
| `AC-012` | The application is deployed to an instructor‑approved environment and its required end‑to‑end w… | — | Azure App Service + Azure SQL, `cems-deploy-azure.yml` | Deploy run + live checks | VERIFIED (live) |
| `AC-013` | The repository includes concise setup documentation describing prerequisites, configuration, da… | — | `README.md` | README review | IMPLEMENTED |

## Use case coverage

| Use case | Main implementation | Key automated evidence | Live demo step |
| --- | --- | --- | --- |
| UC-001 Browse/search events | `EventsController.Index/Details` | EventsControllerTests, EventsHttpTests | Browse, search, filter, page size 10/25/50 |
| UC-002 Account | `AccountController` + Identity | AuthenticationHttpTests | Register, login, logout |
| UC-003 Register for event | `RegistrationService`, `RegistrationsController.Register` | RegistrationServiceTests, Register_* | Participant registers, count changes |
| UC-004 Manage my registrations | `RegistrationsController.Mine/Cancel` | OwnCancellation_*, RegistrationCancel_* | My Registrations → cancel |
| UC-005 Manage events | `EventsController` Create/Edit/Publish/Cancel/Delete | Organizer lifecycle tests | Organizer creates → publishes → cancels |
| UC-006 View registrations | `EventsController.Registrations` | OrganizerOversight_* | Roster on owned Event; foreign → 404 |
| UC-007 Administer access/categories | `AdminUsersController`, `AdminCategoriesController` | OrganizerRole_*, Category* | Grant Organizer, create Category |
| UC-008 Event oversight | `AdminController.Events/CancelEvent` | AdminCancel_*, AdministratorCancel_* | Admin cancels another owner's Event |

## Live and manual evidence

| Scenario (deployed URL https://cems-elian-705bc.azurewebsites.net) | Expected result | Observed | Date |
| --- | --- | --- | --- |
| CI triggered by button (`workflow_dispatch`) | Build + 99 SQL Server tests pass; Release ZIP + SHA-256 | CEMS CI #3 Success, 99/99, digest above | 2026-12-11 |
| CD on push to `main`: CI → checksum → OIDC → deploy → smoke test | Both jobs green; `/Events` HTTP 200 | CEMS Azure Deploy #2 Success | 2026-12-11 |
| Clean clone: restore / build / test | Build succeeded; 99/99 tests | Passed (local LocalDB) | 2026-12-11 |
| UC-001 public catalog | Published upcoming Events, search, Category filter, 10/25/50 paging, Details | Passed | 2026-12-11 |
| UC-002 account | Protected page redirects to Login; register, login, logout; generic invalid-login message | Passed | 2026-12-11 |
| UC-003 register | Registration confirmed; remaining capacity decreases | Passed | 2026-12-11 |
| UC-004 my registrations | List; cancel; capacity released | Passed | 2026-12-11 |
| UC-005 Organizer lifecycle | Owned list; Draft create → Edit → Publish → Cancel; Draft delete | Passed | 2026-12-11 |
| UC-006 roster | Owner sees registrations, current count, remaining capacity | Passed | 2026-12-11 |
| UC-007 Administrator access/categories | Grant/remove Organizer; Category create/edit/delete | Passed | 2026-12-11 |
| UC-008 Administrator oversight | Cross-owner list, page size, cancel another owner's Published Event (owner kept) | Passed | 2026-12-11 |
| Duplicate registration (code walkthrough) | Refused; count unchanged; roster shows one row | Passed | 2026-12-11 |
| Foreign Organizer, non-published Event | `/Events/Details/{id}` and `/Events/Edit/{id}` → 404 Event Not Found, no details disclosed | Passed | 2026-12-11 |
| Persistence (AC-008) | Accounts/roles/Events survive App Service restart | Passed (data present after bootstrap restart) | 2026-12-09 |
| Production role bootstrap | Pre-registered accounts receive Administrator/Organizer after restart; no passwords in config | Passed | 2026-12-09 |
