# CEMS — SRS Traceability Matrix (working record)

Statuses: `NOT STARTED`, `PARTIAL`, `IMPLEMENTED—UNVERIFIED`, `VERIFIED FOR LESSON SLICE`, `VERIFIED`.

## Lesson 1 — SRS to MVC: First Vertical Slice

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project, `wwwroot/css/site.css`, `tests/CampusEvents.Tests`, Git repository | `dotnet build` and `dotnet test` (1 test) pass in CI | **PARTIAL** | MVC architecture contributes to the broader design constraints |
| SRS §9.2 | `GET /Events` → controller → Razor → HTML | `Index_ReturnsViewWithExpectedTemporaryTitle` passes; HTML response to be observed in the browser | **IMPLEMENTED—UNVERIFIED** | Update to `VERIFIED` after the browser Network check |
