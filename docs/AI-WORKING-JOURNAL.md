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

Current position: step 2 is complete, and the data access foundation (connection factory, repositories, Unit of Work, health check) is in place. Domain modelling (step 3) and the schema (step 4) have not started.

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
- **Data access via a scoped `ProtectYouDbContext`** (introduced as `DbSession`, renamed and refactored on 2026-12-12): one connection and at most one transaction per request scope, shared by all repositories and the Unit of Work. Transaction logic (begin, commit, rollback) lives only in the context. `UnitOfWork` is the Application-facing interface that delegates to it. The connection factory is a singleton that only creates new, unopened connections. There is no `SaveChanges()`-style API, because Dapper does no change tracking.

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

**Outcome:** accepted. The user reviewed and committed the changes (`34474e4`).

### 2026-12-12 — SQL Server, Dapper, Repository and Unit of Work setup

**Prompt (summary):** Configure SQL Server connectivity with Dapper. Store `Server=localhost;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;` in `appsettings.json` and support environment-specific overrides. Add `IDbConnectionFactory`, repository interfaces and implementations, and `IUnitOfWork`/`UnitOfWork` with async begin, commit and rollback that share one connection and transaction. Register everything via `AddInfrastructure(configuration)`, add a `SELECT 1;` connectivity endpoint, and demonstrate a claim update plus history insert in one transaction. Do not implement full CRUD.

**What the AI found before coding:**

- There is no SQL Server Database Engine service on this machine; `sqlcmd -S localhost` failed. LocalDB (`MSSQLLocalDB`, SQL Server 2019 Express) works and already has an empty `ProtectYou` database.
- The standards say "never commit connection strings", but the requested string uses Windows authentication and contains no credentials.

**Human decisions (asked via a multiple-choice question):**

1. Connection string: keep the `localhost` string in `appsettings.json` as requested, and override it with LocalDB in `appsettings.Development.json`.
2. Database use: **don't touch any database**; build and run tests without a database. The AI's recommendation, a throwaway integration-test database, was declined.

**What the AI did:**

- **Core:**
  - `ClaimStatus` enum, with the eight statuses from the standards.
  - Minimal `ClaimHistory` entity, with the fields listed in the standards.
  - `ClaimHistoryActions.StatusChanged` constant.
- **Application:** `IUnitOfWork`, `IClaimRepository` (`GetStatusAsync`, `UpdateStatusAsync`) and `IClaimHistoryRepository` (`AddAsync`).
- **Infrastructure:**
  - `IDbConnectionFactory` and `SqlConnectionFactory`, registered as a singleton. They create a new, unopened connection per call.
  - A scoped `DbSession` holding the request's connection and transaction.
  - `ClaimRepository` and `ClaimHistoryRepository`, using async Dapper, `CommandDefinition` with the session transaction, `DynamicParameters`, explicit columns, and `DbType.DateTime2` for timestamps.
  - `UnitOfWork`, which throws on begin-while-active and on commit or rollback without an active transaction, and always disposes and clears the transaction.
  - `DatabaseHealthCheck`, which runs `SELECT 1;` on its own connection and returns a fixed failure description.
  - `AddInfrastructure(configuration)`, which fails fast if `ConnectionStrings:DefaultConnection` is missing.
- **API:** `AddApplicationHealthChecks()` and `MapApplicationHealthChecks()`, which serve `GET /health` with a JSON body (200 or 503). Also updated `Program.cs`, both appsettings files and the `.http` file.
- **Packages (Infrastructure):**
  - Microsoft.Extensions.Configuration.Abstractions 8.0.0, needed for `AddInfrastructure(IConfiguration)`.
  - Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2, needed for `IServiceCollection` (same version SqlClient already brings in).
  - Microsoft.Extensions.Diagnostics.HealthChecks.Abstractions 8.0.34, needed for `IHealthCheck`.
  - No EF Core, MediatR or other frameworks.
- **Tests:** new `tests/ProtectYou.Infrastructure.Tests` project (xUnit, template versions; `coverlet.collector` removed; Microsoft.Extensions.DependencyInjection 8.0.1 and Configuration 8.0.0 added for registration tests). Fake ADO.NET objects record the SQL text, parameters, connection and transaction of every command Dapper executes.
- **Demonstration:** the update-claim-then-insert-history transaction is demonstrated in the unit tests (`UpdateStatusWithHistoryAsync`) rather than in an application service. A service would have needed the status transition rules, which is the claim status feature itself and was explicitly out of scope.

**Assumptions made (minor, documented in the README):** `int` claim IDs; status stored as its text name; provisional table and column names (`dbo.Claims.ClaimId`, `dbo.Claims.Status`, `dbo.ClaimHistory.*`); UTC timestamps.

**Outcome:** pending user review (uncommitted). Refactored by the next entry before review.

### 2026-12-12 — Refactor into a DbContext-style `ProtectYouDbContext`

**Prompt (summary):** Replace the connection and transaction handling with a lightweight `ProtectYouDbContext` in `Infrastructure/Data/`. It should own one lazily opened connection per scope and the transaction lifecycle, implement `IDisposable` and `IAsyncDisposable`, prevent use after disposal, and handle connection states safely. Refactor `UnitOfWork` to use it without duplicating logic, keep the connection factory, and register both as scoped. **Do not create or expand repositories**; only make compatibility changes. Explain the plan before editing.

**Plan given to the user before editing:** rename `DbSession` to `ProtectYouDbContext` and move transaction logic into it from `UnitOfWork`. Make `UnitOfWork` delegate. Leave `IUnitOfWork`, the connection factory and the health check unchanged. Change repositories only in their constructor type.

**What the AI did:**

- **Created `ProtectYouDbContext`** (replacing `DbSession.cs`):
  - Lazy connection.
  - `BeginTransactionAsync`, `CommitTransactionAsync`, `RollbackTransactionAsync`, plus `HasActiveTransaction` and a read-only `Transaction` (previously publicly gettable, internally settable).
  - Nested transactions rejected.
  - Commit or rollback always ends and disposes the transaction, even on failure.
  - `ObjectDisposedException` on every operation after disposal.
- **Behaviour change (safety fix):** previously, if the connection broke during a transaction, the session closed and reopened it, so later commands would run outside the transaction. The context now throws `InvalidOperationException` in that case. With no transaction active, it still reopens.
- **`UnitOfWork`** now holds only the context and the repositories, and delegates the transaction methods. `IUnitOfWork` is unchanged.
- **Repositories:** compatibility-only change in `ClaimRepository` and `ClaimHistoryRepository`. The constructor parameter changed from `DbSession` to `ProtectYouDbContext` and the field was renamed from `_session` to `_dbContext`. SQL and methods are unchanged.
- **DI:** `AddScoped<ProtectYouDbContext>()` replaces `AddScoped<DbSession>()`. Other registrations are unchanged.
- **Tests:**
  - New `ProtectYouDbContextTests` (16 tests).
  - `UnitOfWorkTests` updated for the new type; its disposal test moved to the context tests.
  - Registration tests updated, plus a new scope-level test.
  - The fakes gained `FailOnCommit` and `SimulateConnectionLoss()`.

**Design trade-offs noted:**

- `UnitOfWork` is now a thin delegating class. It is kept because Application cannot reference Infrastructure, so it is the only way application services can control transactions, and it groups the repositories.
- Repositories can technically call `BeginTransactionAsync` on the context directly. By convention only the Unit of Work does; no extra interface was added to enforce this.

**Outcome:** accepted. Committed by the user's request together with the next entry (`5c905db`).

### 2026-12-12 — Repositories and models removed

**Prompt:** "remove the repositories and other added models, interfaces".

**Interpretation:** remove the repositories, their interfaces, and the Core models that existed only for them. Keep `IUnitOfWork` and the infrastructure that earlier tasks explicitly required (`ProtectYouDbContext`, the connection factory and the health check).

**What the AI did:**

- **Deleted:**
  - Repositories: `ClaimRepository`, `ClaimHistoryRepository`.
  - Interfaces: `IClaimRepository`, `IClaimHistoryRepository`.
  - Core models: `ClaimHistory` entity, `ClaimStatus` enum, `ClaimHistoryActions` constants.
- Restored `.gitkeep` in the now-empty `Repositories`, `Entities`, `Enums` and `Constants` folders.
- `IUnitOfWork` and `UnitOfWork` no longer expose `Claims` or `ClaimHistory`; they keep only the transaction members. `UnitOfWork` now takes only `ProtectYouDbContext`.
- `AddInfrastructure` no longer registers repositories.
- **Tests:**
  - Removed the repository tests and the claim-update-with-history transaction demonstration, since they depended on the deleted repositories.
  - Trimmed the fakes to connections and transactions only (removed the command, parameter and recording fakes).
  - Updated the registration tests.
- The README no longer lists the provisional `dbo.Claims` and `dbo.ClaimHistory` columns, or the `int` ID, text status and UTC assumptions, because nothing in the code depends on them now.

**Consequence:** there is no longer any proof that Dapper commands pick up the context's transaction. That needs re-testing when repositories are added.

**Outcome:** accepted. The user reviewed and asked for a commit: `5c905db` "Add Dapper data access foundation with DbContext and Unit of Work".

### 2026-12-12 — Database tables, entities and Dapper repositories

**Prompt (summary):** a detailed task to implement exactly six tables (`User`, `Policy`, `Claim`, `ClaimHistory`, `ClaimPayment`, `Document`), with the column list, types and amount constraints given per table, plus Core entities and enums, repository interfaces in `Application/Interfaces/Repositories`, Dapper implementations, Unit of Work integration, DI, and validation against the `ProtectYou` database. No controllers, services, ClaimCommunication or extra tables.

**What the AI did:**

- **SQL scripts (`database/001`–`006`):**
  - One re-runnable script per table, in the given creation order.
  - All constraints are explicitly named.
  - The specified amount and date checks, plus range checks for every `SMALLINT` enum column.
  - Foreign-key and lookup indexes. Indexes on low-selectivity or unqueried columns were deliberately skipped, and the README records why.
- **Core:**
  - Six entities with no navigation properties or attributes. `DateOnly` for `DATE`, `byte[]` for `ROWVERSION`, nullable where the column allows `NULL`.
  - Five `short`-backed enums: `UserType`, `PolicyStatus`, `ClaimStatus`, `PaymentStatus` and `ClaimHistoryField`.
- **Application:** six repository interfaces with `CancellationToken` on every method.
- **Infrastructure:**
  - Six Dapper repositories. Each command goes through a new `ProtectYouDbContext.CreateCommand` helper, so it always carries the active transaction and the cancellation token.
  - Database-generated values are written back onto the entity using `OUTPUT INSERTED`.
  - `ClaimRepository.UpdateAsync` uses `RowVersion` for optimistic concurrency.
- **Unit of Work and DI:** `IUnitOfWork` exposes the six repositories. `AddInfrastructure` registers them as scoped, one registration per service.
- **Tests:**
  - Updated the unit tests for the new constructor.
  - Added DI tests: single scoped registrations, and the Unit of Work exposing the scope's repository instances.
  - Added 30 SQL Server integration tests: schema, every repository, constraints, and Unit of Work commit, rollback and shared transaction. They run against a throwaway LocalDB database.

**Decisions the AI made where the brief was silent (documented in the README Assumptions):**

- **Enum values:**
  - `ClaimStatus` 1–8 follows the lifecycle order in the standards.
  - `PolicyStatus` is Active, Expired, Cancelled.
  - `PaymentStatus` is Pending, Completed, Failed, the three statuses named in the standards.
  - `ClaimHistoryField` lists the six claim fields that can change after creation.
- **Foreign-key nullability:** every foreign key is `NOT NULL` except `ClaimHistory.ActionTakenBy`, the only column the brief marked `NULL`. Consequence: `Claim.AdjusterId` must be set when a claim is created. Flagged for the user to confirm.
- **Timestamps:** creation timestamps come from the database (`SYSUTCDATETIME()`), including `Claim.CreatedOn`. That column has no `DEFAULT` in the brief, so the INSERT supplies `SYSUTCDATETIME()` instead of adding a default.
- **`ClaimRepository.UpdateAsync`:** changes only the mutable fields and returns `false` for a missing or concurrently modified claim rather than throwing.
- **Extra payment methods:** `IClaimPaymentRepository` has `GetByIdAsync` and `UpdateStatusAsync` in addition to the brief's examples, because a payment moves from Pending to Completed or Failed.
- **No document delete:** `IDocumentRepository` has no `DeleteAsync`. The brief made it conditional ("if appropriate"), and the README assumes documents are immutable once attached. The AI first implemented it, then removed it for this reason.
- **No custom date handler:** no Dapper type handler was added for `DateOnly`. The integration tests showed Dapper 2.1.100 with SqlClient 7.1.2 maps `DATE` to `DateOnly` natively.
- **No exception middleware:** centralized exception middleware was not added, because the task excluded API work. Outside Development, unhandled exceptions return a bare 500 without SQL details. This is recorded as a known limitation.

**Problems found and fixed during validation:**

- **Flaky ordering:** a claim-list test failed in one run. Two claims inserted back to back can share a `CreatedOn` value, so `ORDER BY CreatedOn DESC` was not deterministic. `ClaimNumber` was added as a tie-breaker, and the test no longer assumes insertion order.
- **Test data types:** xUnit does not convert integer `[InlineData]` values to `double?`, so those values were written as `double` literals.

**Outcome:** pending user review (uncommitted). Refined by the next entry before review.

### 2026-12-12 — SQL moved into query classes; repeated connection handling removed

**Prompt:** "make the sql queries into new files (consts), create file like ClaimQueries, and place all the queries as strings there as static. use them in the repo. also is there any way to eliminate the repeated getting connection??"

**What the AI did:**

- **Query classes:** added `Infrastructure/Queries/` with one `internal static` class per table (`UserQueries`, `PolicyQueries`, `ClaimQueries`, `ClaimHistoryQueries`, `ClaimPaymentQueries`, `DocumentQueries`).
  - Each query is a `public const string`, which in C# is implicitly static.
  - Each class shares its column list through a private `const` that the queries embed with const string interpolation.
  - The classes are `internal` so the SQL stays an Infrastructure detail.
- **Dapper wrappers:** added `QueryAsync`, `QuerySingleOrDefaultAsync`, `QuerySingleAsync`, `ExecuteScalarAsync` and `ExecuteAsync` to `ProtectYouDbContext`.
  - Each gets the scope's open connection and builds the command with the active transaction and cancellation token.
  - `CreateCommand` is now private, so repositories can't build a command that misses the transaction.
- **Repositories:** most methods are now one line; they no longer touch `DbConnection` or Dapper directly.
- **Tests:** the shared-transaction integration test now checks `@@TRANCOUNT` through the context's `ExecuteScalarAsync`.

**Alternative considered:** a `RepositoryBase` class holding the same helpers. Rejected, because the context already owns the connection and transaction, and a base class would add inheritance for no extra benefit.

**Outcome:** pending user review (uncommitted). Refined by the next entry before review.

### 2026-12-12 — Database models and AutoMapper

**Prompt (summary):** introduce internal `Db`-prefixed models for the six tables, map them to Core entities with AutoMapper, and make the Dapper repositories use the models. Repository interfaces stay on Core entities. No schema, controller, or service changes.

**What the AI did:**

- **Models** in `Infrastructure/Models/`: `DbUser`, `DbPolicy`, `DbClaim`, `DbClaimHistory`, `DbClaimPayment`, `DbDocument`. Property names match the columns. Enums are `short`. The classes are `internal`, with `InternalsVisibleTo` for the test project, so the API project cannot reference them.
- **Profile** `Infrastructure/Mapping/DatabaseMappingProfile.cs`. Each pair is mapped both ways. Enum members are explicitly cast to and from `short`. Names that already match (including `DateOnly`, nullable decimals, `Guid?` and `byte[]` row version) use convention mapping.
- **Repositories** take `IMapper`. Reads query a `Db` model and map it to the entity, returning `null` before mapping when the row is missing. Writes map the entity to a `Db` model and pass that object to Dapper. `OUTPUT` results (`CreatedOn`, `RowVersion`, and the other generated timestamps) stay small private types, because they are not full rows.
- Enum filter parameters (`UserType`, `Status`, completed `PaymentStatus`) are passed as `short`, not as the enum.
- **DI:** `AddInfrastructure` calls `AddAutoMapper` once. `IMapper` is a singleton. Existing context, repository and Unit of Work registrations are unchanged.
- **Tests:** mapping round-trips for all six types (nullables, enums, row version) plus `AssertConfigurationIsValid`. A fake command records Dapper parameter `DbType`, so inserts and enum filters are checked to send `Int16` rather than an enum (`Int32`) or a name.

**Package choice:**

- AutoMapper **14.0.0** is MIT but NuGet reports three high-severity advisories (GHSA-rvv3-g6hj-g44x, GHSA-6vhm-j9h7-f9gh, GHSA-gpwp-5797-mjff).
- **16.3.0** is patched but its `net8.0` assets depend on `Microsoft.Extensions.*` 10.0.0.
- **15.1.4** is the patched 15.x release whose `net8.0` dependencies stay on 8.x (`Microsoft.Extensions.Logging.Abstractions` 8.0.0, `Microsoft.Extensions.Options` 8.0.0, `Microsoft.IdentityModel.JsonWebTokens` 8.14.0). Installed this version.
- 15.x is dual-licensed. No license key is in the repository. Without one, AutoMapper logs a warning and mapping still runs. `AUTOMAPPER_LICENSE_KEY` can be set outside the repo.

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

- **Throwaway integration-test database (2026-12-12):** the AI recommended that integration tests create a temporary database with minimal `Claims` and `ClaimHistory` tables, to prove commit and rollback against real SQL Server. The user chose not to touch any database. As a result, commit and rollback were verified with fake ADO.NET objects only.
- **Running the schema scripts against `ProtectYou` (2026-12-12):** the AI proposed running the six scripts twice against the real `ProtectYou` LocalDB database and querying the catalog. The user skipped this step, so the scripts have been run only against the throwaway integration-test databases.
- **Further runtime checks (2026-12-12):** the user skipped three proposed steps. The first was calling `/health` with the default `localhost` configuration to observe the failure response. The second was stopping the API process the AI had started. The third was upgrading the test project's packages to fix a vulnerability advisory (see section 7).

### Mistakes made by the AI

- **Unintended database query (2026-12-12):** when restarting the API to test `/health` against `localhost`, the AI stopped only the PowerShell wrapper of the earlier Development instance, so the `dotnet` process kept port 5299. The new instance failed to bind, and the `/health` call was answered by the Development instance. That instance ran `SELECT 1;` against LocalDB, contrary to the user's "don't touch any database" choice. The query was read-only and created or changed nothing. The AI first misread the Healthy response as a server on `localhost`, then found the cause from the startup log ("address already in use"). Lesson: confirm which process owns the port, and stop the actual `dotnet` process, before reusing a port.

---

## 7. Implementation Validation and Testing

### 2026-12-12 — Solution setup

| Check | Command | Result |
|---|---|---|
| Restore | `dotnet restore` | Succeeded for all projects |
| Build | `dotnet build ProtectYou.sln` | Succeeded, 0 warnings, 0 errors |
| Vulnerable packages | `dotnet list package --vulnerable --include-transitive` | No vulnerable packages reported for any project |
| Build after solution move | `dotnet build ProtectYou.sln` (from repository root) | Succeeded, 0 warnings, 0 errors |

### 2026-12-12 — SQL Server, Dapper, Repository and Unit of Work

| Check | Command / method | Result |
|---|---|---|
| Build (before tests were added) | `dotnet build ProtectYou.sln` | Succeeded, 0 warnings, 0 errors |
| Build (with tests) | `dotnet build ProtectYou.sln` | Succeeded, 0 warnings, 0 errors |
| Unit tests | `dotnet test ProtectYou.sln` | **18 passed**, 0 failed, 0 skipped |
| DI validation at startup | Ran the API DLL in Development (`ValidateOnBuild` and `ValidateScopes` are on in Development) and fetched `/swagger/v1/swagger.json` | Started; Swagger returned 200 |
| `/health` | `GET /health`, served by the Development instance (LocalDB) | 200: `{"status":"Healthy","checks":[{"name":"database","status":"Healthy","description":"Database connection succeeded."}]}`. Not intended; see "Mistakes made by the AI" |
| `/health` failure path | Planned against the default `localhost` configuration | **Not run** (skipped by the user) |
| Vulnerable packages | `dotnet list package --vulnerable --include-transitive` | API, Application, Core, Infrastructure: none. **Infrastructure.Tests: two High advisories** in transitive `System.Net.Http` 4.3.0 and `System.Text.RegularExpressions` 4.3.0, pulled in by the xUnit 2.5.3 template packages. An upgrade to xUnit 2.9.3 and current 3.x runner / 17.x Test SDK was proposed but **not run** (skipped by the user). Test-only; not shipped with the API. |

Environment note: `dotnet run` failed with "Access is denied" when starting the generated `ProtectYou.API.exe`, so the API was run as `dotnet bin\Debug\net8.0\ProtectYou.API.dll`. This looks like a local policy restriction on the app host executable; it was not investigated further.

### 2026-12-12 — `ProtectYouDbContext` refactor

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln` | **Failed for an environmental reason, not compilation:** MSB3027 could not copy `ProtectYou.Infrastructure.dll` into `src/ProtectYou.API/bin`, because the API instance started in the previous task (`dotnet bin\Debug\net8.0\ProtectYou.API.dll --urls http://localhost:5299`, PID 44432) still had the file open. All other projects built. |
| API compilation | `dotnet build src/ProtectYou.API/ProtectYou.API.csproj -o <temp folder>` | Succeeded, 0 warnings, 0 errors |
| Unit tests | `dotnet test ProtectYou.sln --no-build` | **34 passed**, 0 failed, 0 skipped |
| Leftover references | `rg "DbSession\|_session" src tests` | None |

The locked-file failure will clear once that API process is stopped. The AI did not stop it, because the user had skipped that step earlier.

### 2026-12-12 — Repositories and models removed

| Check | Command / method | Result |
|---|---|---|
| Leftover references | `rg` for the removed type names and `ProtectYou.Core.` usings in `src` and `tests` | None |
| Solution build | `dotnet build ProtectYou.sln` | Same environmental failure (MSB3027/MSB3021): the API's `bin` DLLs are locked by the still-running API process (PID 44432). All 30 warnings are file-copy retries from that lock. |
| API compilation | `dotnet build src/ProtectYou.API/ProtectYou.API.csproj -o <temp folder>` | Succeeded, 0 warnings, 0 errors |
| Unit tests | `dotnet test ProtectYou.sln --no-build` | **30 passed**, 0 failed, 0 skipped |

### 2026-12-12 — Database tables, entities and Dapper repositories

The API process from an earlier task (PID 44432) still locks `src/ProtectYou.API/bin`. To avoid stopping it, the solution was built and tested with `--artifacts-path` pointing at a temporary folder, which builds every project without writing to the locked folder.

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln --artifacts-path <temp>` | Succeeded, 0 warnings, 0 errors |
| All tests | `dotnet test ProtectYou.sln --artifacts-path <temp> --no-build` | First run: 63 passed, 1 failed (the flaky ordering test above). After the fix: **64 passed**, 0 failed, 0 skipped, on three consecutive runs |
| Test database cleanup | Count of `ProtectYou_IntegrationTests_%` databases on LocalDB after the runs | 0 |
| Scripts against the `ProtectYou` database | `sqlcmd -d ProtectYou -i database\00N_*.sql` (twice) plus catalog queries | **Not run** (skipped by the user). The `ProtectYou` database still has no tables |
| Scripts in a fresh database | Integration fixture: `CREATE DATABASE`, then all six scripts run **twice** | Succeeded both times (proves creation order and re-runnability) |

`DocumentRepository.DeleteAsync` was removed after these runs, together with the delete assertions in `DocumentRepository_CreatesAndReads`, which now asserts missing-document lookups instead. **The rebuild and test rerun after that removal were not run** (skipped by the user). The results above therefore describe the code with `DeleteAsync` still present. The removal was verified by the next run below.

### 2026-12-12 — Query classes and context Dapper wrappers

| Check | Command / method | Result |
|---|---|---|
| Leftover connection handling | `rg "using Dapper\|GetOpenConnectionAsync\|CreateCommand" src/ProtectYou.Infrastructure/Repositories` | None |
| Solution build | `dotnet build ProtectYou.sln --artifacts-path <temp>` | Succeeded, 0 warnings, 0 errors |
| All tests | `dotnet test ProtectYou.sln --artifacts-path <temp> --no-build` | **64 passed**, 0 failed, 0 skipped (also covers the `DeleteAsync` removal) |
| Test database cleanup | Count of `ProtectYou_IntegrationTests_%` databases | 0 |

### 2026-12-12 — Database models and AutoMapper

| Check | Command / method | Result |
|---|---|---|
| Solution build and tests | `dotnet build` / `dotnet test` with `--artifacts-path` | **Not run.** The commands were skipped in this session, so no pass count is claimed. |

### Automated tests

`tests/ProtectYou.Infrastructure.Tests`. Test counts so far:

- 18 on the first run (2026-12-12).
- 34 after the `ProtectYouDbContext` refactor.
- 30 after the first repositories were removed.
- **64** after the database layer task: 34 unit tests and 30 SQL Server integration tests.

The integration tests (trait `Category=Integration`) run against a throwaway LocalDB database:

- **Schema:**
  - The script order.
  - Exactly six tables.
  - Every PK and unique key.
  - All nine foreign keys with their columns.
  - All CHECK and DEFAULT constraint names.
  - All nonclustered indexes.
  - Column types and nullability against the conventions.
  - Each Claim amount rule, the Policy date and coverage rules, payment amount, file size, user type, a foreign key and claim-number uniqueness, each rejected by SQL Server.
- **Repositories:**
  - Every column round-trips for each entity, including `DateOnly`, `decimal`, nullable values and `RowVersion`.
  - Enums are stored as `SMALLINT` numbers.
  - Lookups by number, adjuster, status, email, type and user.
  - Missing records return `null` or an empty list.
  - Claim update persists only the mutable fields, refreshes `UpdatedOn` and `RowVersion`, and returns `false` for a stale `RowVersion` or a missing claim.
  - History ordering and nullable `ActionTakenBy`.
  - The completed-payment sum counts only Completed payments, including after a status update.
- **Unit of Work (resolved through the real DI registration):**
  - Commit persists a claim update and its history together.
  - Rollback discards claim, history, payment and document writes.
  - A SQL failure mid-transaction rolls back the earlier writes.
  - Repositories share one connection, and `@@TRANCOUNT` is 1 on it. A document insert succeeds against an uncommitted claim, which only works when both run in the same transaction.

Unit test coverage:

- **`ProtectYouDbContext`:**
  - No connection created at construction.
  - Opens on first use and reuses one connection.
  - Reopens after a connection loss when no transaction is active, but throws when a transaction is active.
  - Begin uses the scope's connection; nested begin throws and keeps the existing transaction.
  - Commit and rollback end the transaction; a failed commit rethrows and leaves no active transaction.
  - Commit or rollback without a transaction throws; a new transaction can start after a commit.
  - Async and sync disposal release the transaction and connection; disposal is idempotent; every operation throws `ObjectDisposedException` after disposal.
- **DI scope test:** a transaction begun through the resolved `IUnitOfWork` is visible on the scope's `ProtectYouDbContext`. Disposing the scope disposes the uncommitted transaction (without committing) and the connection.

Tests from the first run:

- **Unit of Work:**
  - Begin opens one connection and starts a transaction.
  - Commit and rollback complete, dispose and clear the transaction.
  - Begin-while-active, commit or rollback with no transaction, and commit-after-commit all throw.
- **Transaction demonstration:** update claim, then insert history. On success, both commands run on the same connection and the same transaction, and it commits. When the history insert fails, both ran in that transaction and it rolls back without committing.
- **Repositories outside a transaction:** reuse the scope's single connection, with no transaction.
- **`GetStatusAsync`:** returns `null` for a missing claim.
- **Disposal:** disposing the session disposes an uncommitted transaction and the connection.
- **DI registration** (`ValidateScopes` and `ValidateOnBuild`):
  - All services resolve.
  - The Unit of Work exposes the same repository instances the scope resolves.
  - One `DbSession` per scope, different across scopes.
  - A missing or blank connection string throws.
- **`SqlConnectionFactory`:** returns a new, closed `SqlConnection` on each call.

Not covered: business rules (status transitions, approval status, cumulative payment limit). They are not implemented yet; they belong to the planned Application services.

### Manual testing

See the runtime checks in the table above. No business functionality exists yet.

---

## 8. Final Reflection

> To be completed at the end of the assessment.

Planned topics:

- Where AI assistance saved the most time
- Where AI output needed correction, and how problems were caught
- What would be done differently
- How confident I am in AI-generated parts of the codebase, and why
