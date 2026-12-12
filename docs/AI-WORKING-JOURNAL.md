# AI Working Journal — ProtectYou Claims Workbench

This journal records how AI assistance was used while building the ProtectYou Claims Workbench: what was asked, what the AI produced, what was accepted, rejected or changed, and how the results were checked.

Only real interactions and verified outcomes are recorded. Sections without entries say so explicitly.

---

## 1. Assessment Overview

Build a fullstack **Claims Workbench** for ProtectYou Insurance, which processes motor and property claims across six markets. Adjusters currently rely on legacy screens, spreadsheets and email.

Core capabilities requested:

- Caseload management (view and filter assigned claims)
- Claim detail and history
- Status transitions
- Document attachment
- Repairer communication

Constraints: C#/.NET or Java/Spring Boot backend; justified frontend and database choices; must run locally; no deployment pipeline required.

The brief is deliberately underspecified. Decomposition, service boundaries, data model and prioritization are part of the assessment.

## 2. Problem Decomposition Approach

1. **Fix the stack and constraints first.** Backend, frontend and database choices, with justifications, before writing code.
2. **Set up a layered solution skeleton.** Agree project boundaries and dependency direction before any feature code, so features land in the right place.
3. **Model the domain.** Entities, enums and the claim status state machine in `ProtectYou.Core`.
4. **Define the database schema** for SQL Server.
5. **Build features as vertical slices** in priority order: caseload, then claim detail, then status transitions, then documents, then messaging. Each slice goes through repository, service, controller and UI.
6. **Validate each slice** with a build and tests before moving on.

Current position: step 2 is complete. Steps 3 onwards have not started.

## 3. Initial Technology Decisions

| Area | Decision | Rationale (summary) |
|---|---|---|
| Backend | ASP.NET Core, .NET 8 | Allowed by the brief; strong fit for a transactional, relational domain. `net8.0` was already the target of the initial Visual Studio project and was kept. |
| Data access | Dapper + Microsoft.Data.SqlClient | Explicit, reviewable SQL for a filter-heavy caseload. No migrations; schema is hand-written. |
| Database | SQL Server LocalDB | Relational integrity, transactions, `rowversion` concurrency, zero-install on Windows. |
| Frontend | Angular 19 (planned) | Opinionated structure for a form-heavy, route-heavy internal tool. Version set by the engineering standards. |
| API docs | Swashbuckle (Swagger) | Already used by the initial project; OpenAPI output can drive a generated Angular client. |

**Change from the earlier plan:** the first README draft named EF Core for data access and used the project names `ProtectYou.Api` and `ProtectYou.Domain`. The solution setup specified Dapper and the names `ProtectYou.API` and `ProtectYou.Core`, and the README was updated to match.

## 4. Architecture Decisions

- **Lightweight Clean Architecture in a modular monolith.** Four projects: `ProtectYou.API`, `ProtectYou.Application`, `ProtectYou.Core`, `ProtectYou.Infrastructure`.
- **Dependency direction:** API → Application, API → Infrastructure, Application → Core, Infrastructure → Application, Infrastructure → Core. Core has no dependencies.
- **Repository interfaces live in Application** and are implemented in Infrastructure, so Application has no dependency on Dapper or SQL Server.
- **No CQRS, MediatR or AutoMapper.** These were explicitly excluded to keep the setup minimal.
- **Projects live under `src/`**, with the solution file at the repository root.
- **Multi-market:** single schema with a `MarketId` discriminator rather than schema-per-market (planned).

---

## 5. AI Interaction Log

Tool: AI coding agent in Grok Build, working directly in the repository.

### 2026-12-12 — Solution and project setup

**Prompt (summary):** Create four projects (API, Application, Core, Infrastructure) in the existing `ProtectYou` solution with specified responsibilities, references, folders and packages (Dapper, Microsoft.Data.SqlClient, Swashbuckle). Keep the existing target framework, preserve existing files, and add no sample code or extra frameworks. Restore and build.

**What the AI found:**

- The existing solution contained one project, `ProtectYou.csproj`, a Visual Studio Web API template (WeatherForecast sample, Swashbuckle 6.6.2, Dockerfile) targeting `net8.0`.
- Installed SDKs were 6.0.428 and 9.0.301, with no .NET 8 SDK and no `global.json`. Builds use SDK 9.0.301 to target `net8.0`.

**What the AI did:**

- Created the four projects under `src/`, all targeting `net8.0` with nullable reference types enabled.
- Placed them outside the template project's folder, because SDK-style projects automatically compile every `.cs` file under their directory.
- Removed generated template samples from the new projects (`WeatherForecast*`, `Class1.cs`).
- Created the requested folders, each with a `.gitkeep`.
- Added the project references and installed Dapper 2.1.100 and Microsoft.Data.SqlClient into Infrastructure. Swashbuckle 6.6.2 came from the Web API template and matches the original project.

**Outcome:** accepted.

### 2026-12-12 — Solution cleanup

**Prompt (summary):** The AI recommended removing the original template project from the solution and moving the solution file to the root. The user chose to remove the template project from the solution while keeping its files on disk, and to move `ProtectYou.sln` to the repository root.

**What the AI did:** removed `ProtectYou.csproj` from the solution, moved `ProtectYou.sln` to the root, rewrote the project paths inside it, and rebuilt.

**Outcome:** accepted.

### 2026-12-12 — Documentation setup

**Prompt (summary):** Create an initial `README.md` and this journal, then commit both.

**What the AI did:** rewrote the existing README to reflect the actual solution (Dapper, real project names, current layout) while keeping the earlier planning content (Angular, LocalDB, multi-market model, API contract, assumptions). Every unimplemented feature is marked as planned. Created this journal and initialized the git repository to commit the documentation.

**Outcome:** pending review.

### 2026-12-12 — Engineering standards adopted

**Prompt (summary):** The user provided a full engineering standards document (architecture, C#/API, SQL Server/Dapper, claim business rules, Angular 19, security, testing, AI assistant instructions, scope, definition of done). The user asked for it to be saved as a skill and followed for every change.

**What the AI did:**

- Saved the document verbatim as a project skill: `.cursor/skills/protectyou-engineering-standards/SKILL.md`.
- Added an always-applied project rule, `.cursor/rules/engineering-standards.mdc`, that points to the skill. A skill is only loaded when the agent judges it relevant; the rule makes the standards apply to every change.

**Human decisions recorded in the standards:** the claim status lifecycle and allowed transitions, the financial and approval rules, and the MVP scope (which adds a dashboard, financial assessment and approval, and payment tracking).

**Outcome:** accepted.

### 2026-12-12 — README aligned with the standards; review workflow agreed

**Context:** After adopting the standards, the AI pointed out where the README conflicted with them. The user asked for the README to be updated, and set two standing instructions:

1. Update the README and related documents, including this journal, with every change.
2. Do not commit until the user has reviewed the changes.

**What the AI did:**

- Updated `README.md`:
  - The frontend is now Angular 19.
  - The planned module list now matches the in-scope priorities in the standards.
  - New Business Rules section: claim lifecycle, financial amounts and rules, approval status, audit history.
  - New Scope section with the out-of-scope list from the standards.
  - Added the `Payment` entity and renamed `ClaimStatusHistory` to `ClaimHistory`.
  - Repairer communication is now basic communication tracking, not message threads.
  - Added the planned database type conventions and HTTP status code conventions.
  - Linked the README to the standards.
- Payments, financial assessment, history and repairer communication endpoints are listed as still to be defined; no endpoint paths were invented.
- Added a "Review workflow" section to `.cursor/rules/engineering-standards.mdc` with both instructions, so they apply in future sessions.
- Left all changes uncommitted for review.

**Outcome:** pending user review (uncommitted).

---

## 6. AI Suggestions Rejected or Modified

### Microsoft.Data.SqlClient version (modified by the AI before acceptance)

- **Initial result:** `dotnet add package` without a version installed the newest release, Microsoft.Data.SqlClient **8.0.0**.
- **Problem:** on `net8.0`, 8.0.0 pulls in .NET 10 runtime packages (e.g. System.Text.Json 10.0.15, Microsoft.Extensions.* 10.0.15), mixing runtime generations in a .NET 8 app.
- **Change:** pinned to **7.1.2**, the newest release whose `net8.0` dependencies are all 8.x. The nuspec dependency groups for 6.1.x, 7.1.2 and 8.0.0 were compared before choosing. 7.1.2 also avoids the Azure.Identity dependency chain present in 6.1.x.

### README terminal statuses (corrected to match the standards)

- **Earlier content:** the first README (carried over from the original planning notes) stated "Closure and cancellation are statuses".
- **Problem:** the standards define the full status list, which has no Closed or Cancelled status. `Rejected` and `Settled` are the terminal statuses.
- **Change:** the README now says claims are never deleted and that `Rejected` and `Settled` are terminal. The assumption "status transitions are constrained" was also removed from the Assumptions list, because the transitions are now specified rather than inferred.

### Suggestions rejected by the user

None recorded yet.

---

## 7. Implementation Validation and Testing

### 2026-12-12 — Solution setup

| Check | Command | Result |
|---|---|---|
| Restore | `dotnet restore` | Succeeded for all projects |
| Build | `dotnet build ProtectYou.sln` | Succeeded, 0 warnings, 0 errors |
| Vulnerable packages | `dotnet list package --vulnerable --include-transitive` | No vulnerable packages reported for any project |
| Build after solution move | `dotnet build ProtectYou.sln` (from repository root) | Succeeded, 0 warnings, 0 errors |

### Automated tests

None yet. No test projects exist.

### Manual testing

None yet. No functionality has been implemented.

---

## 8. Final Reflection

> To be completed at the end of the assessment.

Planned topics:

- Where AI assistance saved the most time
- Where AI output needed correction, and how problems were caught
- What would be done differently
- How confident I am in AI-generated parts of the codebase, and why
