# ProtectYou — Claims Workbench

A fullstack **Claims Workbench** for ProtectYou Insurance: a unified, adjuster-facing interface to manage a caseload, review claim details, move claims through their lifecycle, assess and approve amounts, track payments, attach documents, and track communication with partner repairers.

**Stack:** ASP.NET Core (.NET 8) · Dapper · SQL Server (LocalDB) · Angular 19

> **Status: Database layer in place.** The .NET solution builds. SQL scripts for six tables, Core entities and enums, Dapper repositories and a Unit of Work that exposes them are implemented and tested against SQL Server (LocalDB), with a `/health` endpoint. No application services, business workflows, business API endpoints or frontend exist yet. Everything below marked **(Planned)** is design intent, not implemented behaviour.

---

## Assessment Context

This repository is a technical assessment. The brief is **deliberately underspecified**; part of what is being assessed is:

- How the problem is decomposed
- Where the service boundaries sit
- What the data model looks like
- What a claims adjuster actually needs to see
- What gets prioritized, and what gets consciously deferred

The brief states the backend is being built by a separate team, but the task here is to build **both the backend and the frontend**. The scope, API contract, data model and frontend structure are ours to define.

AI-assisted development is part of the process and is recorded in [`docs/AI-WORKING-JOURNAL.md`](docs/AI-WORKING-JOURNAL.md).

Engineering standards (architecture, coding conventions, database rules, business rules, testing and AI assistant instructions) are defined in [`.cursor/skills/protectyou-engineering-standards/SKILL.md`](.cursor/skills/protectyou-engineering-standards/SKILL.md). That document is the source of truth; the business rules summarized below are taken from it.

## Problem Statement

ProtectYou Insurance processes **motor and property claims across six markets**. Claims adjusters currently work from a fragmented mix of legacy screens, spreadsheets and email threads. The business wants a modern Claims Workbench to replace that patchwork.

### Technology constraints from the brief

| Area | Constraint | Choice |
|---|---|---|
| **Backend** | C#/.NET or Java/Spring Boot | ASP.NET Core (.NET 8) |
| **Frontend** | Any, must be justified | Angular 19 (Planned) |
| **Database** | Any, must be justified | SQL Server (LocalDB for local dev) |
| **Deployment** | No pipeline required | None — local only |
| **Runtime** | Must run locally | SQL Server LocalDB, no containers |

---

## Technology Stack

| Layer | Technology | Status |
|---|---|---|
| Runtime / target framework | .NET 8 (`net8.0`) | In place |
| Web API | ASP.NET Core Web API (controllers) | In place (only `/health` so far) |
| API documentation | Swashbuckle.AspNetCore 6.6.2 (Swagger / OpenAPI) | In place |
| Data access | Dapper 2.1.100, AutoMapper 15.1.4 | In place: `ProtectYouDbContext`, database models, six repositories and Unit of Work |
| SQL Server driver | Microsoft.Data.SqlClient 7.1.2 | In place: connection factory |
| Configuration / DI / health checks | Microsoft.Extensions.Configuration.Abstractions 8.0.0, DependencyInjection.Abstractions 8.0.2, Diagnostics.HealthChecks.Abstractions 8.0.34 | In place (Infrastructure) |
| Tests | xUnit 2.5.3, Microsoft.NET.Test.Sdk 17.8.0 | In place (unit tests, no database) |
| Database | SQL Server (`localhost` by default, LocalDB in Development) | No schema yet |
| Frontend | Angular 19 | Planned |

### Why ASP.NET Core

Permitted by the brief and a strong fit for this domain. The claims domain is transactional and relational, and ASP.NET Core's model binding, validation and `ProblemDetails` support give a consistent error contract out of the box.

### Why Dapper (rather than EF Core)

Dapper keeps SQL explicit. The caseload view is a filter-heavy query problem (status, market, adjuster, date range, value), and hand-written SQL makes the indexes and query shape visible and reviewable. Trade-off accepted: no migrations or change tracking. Schema scripts and concurrency handling must be written by hand.

### Why SQL Server

- **The data is relational and integrity matters.** Claims, policies, adjusters, repairers, documents and status history form a graph of foreign keys. Status transitions and assignment changes need real transactions and constraints.
- **Filtering and reporting are first-class.** The caseload view is a SQL problem, with indexes.
- **Optimistic concurrency.** `rowversion` columns support safe concurrent edits by multiple adjusters.
- **Zero-install locally.** LocalDB ships with Visual Studio's data workload or the SQL Server Express installer. No Docker or service to manage.

Trade-off accepted: LocalDB is Windows-only and single-user. Pointing at a full SQL Server instance only requires a different connection string.

### Why Angular 19 (Planned)

- The workbench is a line-of-business app with deep routes and heavy forms. Angular's standalone components, DI, lazy-loaded feature routes and typed reactive forms match that shape.
- Strict TypeScript end-to-end, with typed request and response models for the API contract.
- RxJS suits filtered, debounced, paginated caseload queries (`switchMap`) and loading related data together (`forkJoin`).

Trade-off accepted: heavier than React or Svelte for a small app, but the structure pays off for a form-heavy internal tool.

---

## Solution Architecture

A lightweight Clean Architecture inside a **modular monolith**: one deployable with clear internal seams. Distributed services would be unjustified complexity for a single-team, single-database tool.

### Solution layout (current)

```
ProtectYou/
├── ProtectYou.sln
├── README.md
├── .cursor/
│   ├── rules/engineering-standards.mdc
│   └── skills/protectyou-engineering-standards/SKILL.md
├── database/                      001_Create_User.sql … 006_Create_Document.sql (run in number order)
├── docs/
│   └── AI-WORKING-JOURNAL.md
├── src/
│   ├── ProtectYou.API/
│   │   ├── Controllers/
│   │   ├── Middleware/
│   │   ├── Extensions/            HealthCheckExtensions.cs
│   │   └── Program.cs
│   ├── ProtectYou.Application/
│   │   ├── Interfaces/            IUnitOfWork
│   │   │   └── Repositories/      IUserRepository, IPolicyRepository, IClaimRepository,
│   │   │                          IClaimHistoryRepository, IClaimPaymentRepository, IDocumentRepository
│   │   ├── Services/
│   │   ├── DTOs/
│   │   └── Validators/
│   ├── ProtectYou.Core/
│   │   ├── Entities/              User, Policy, Claim, ClaimHistory, ClaimPayment, Document
│   │   ├── Enums/                 UserType, PolicyStatus, ClaimStatus, PaymentStatus, ClaimHistoryField
│   │   └── Constants/
│   └── ProtectYou.Infrastructure/
│       ├── Data/                  IDbConnectionFactory, SqlConnectionFactory, ProtectYouDbContext, DatabaseHealthCheck
│       ├── Models/                Internal row types: DbUser, DbPolicy, DbClaim, DbClaimHistory,
│       │                          DbClaimPayment, DbDocument
│       ├── Mapping/               DatabaseMappingProfile (Core entity ↔ Db model, enums as SMALLINT)
│       ├── Queries/               SQL text as constants: UserQueries, PolicyQueries, ClaimQueries,
│       │                          ClaimHistoryQueries, ClaimPaymentQueries, DocumentQueries
│       ├── Repositories/          Dapper implementations of the six repository interfaces
│       ├── UnitOfWork/            UnitOfWork
│       └── Extensions/            ServiceCollectionExtensions (AddInfrastructure)
└── tests/
    └── ProtectYou.Infrastructure.Tests/
        ├── Fakes/                 In-memory ADO.NET fakes for unit tests
        └── Integration/           SQL Server tests (schema, repositories, Unit of Work)
```

The `ProtectYou/` folder at the root holds the original Visual Studio Web API template project. It is no longer part of the solution and can be deleted.

Planned addition: `src/ProtectYou.Web/` (Angular 19, organised by feature under `core/`, `shared/` and `features/`).

### Project dependencies

```
ProtectYou.API ──────────► ProtectYou.Application ──► ProtectYou.Core
      │                            ▲                        ▲
      └──► ProtectYou.Infrastructure ┴────────────────────────┘
```

| Project | References |
|---|---|
| ProtectYou.API | Application, Infrastructure |
| ProtectYou.Application | Core |
| ProtectYou.Infrastructure | Application, Core |
| ProtectYou.Core | None |

### Project responsibilities

| Project | Responsibility |
|---|---|
| **ProtectYou.API** | ASP.NET Core host: controllers, middleware, API configuration, Swagger/OpenAPI, dependency-injection composition root (`Program.cs`). |
| **ProtectYou.Application** | Use-case layer: service interfaces and implementations, DTOs, validators, application-level workflows. Defines repository interfaces that Infrastructure implements. |
| **ProtectYou.Core** | Domain: entities, enums, domain constants and domain-level business rules (e.g. the claim status state machine). Has no project or infrastructure dependencies. |
| **ProtectYou.Infrastructure** | SQL Server integration: connection factory, Dapper repository implementations and DI registration for data access. |
| **ProtectYou.Infrastructure.Tests** | xUnit tests. Unit tests cover `ProtectYouDbContext`, AutoMapper configuration, the Unit of Work and DI registration with in-memory fake ADO.NET objects. Integration tests (trait `Category=Integration`) create a throwaway SQL Server database, run the `database/` scripts and test the schema, every repository and Unit of Work transactions. |

### Data access

| Piece | Location | Lifetime | Role |
|---|---|---|---|
| `IDbConnectionFactory` / `SqlConnectionFactory` | Infrastructure `Data/` | Singleton | Creates a **new, unopened** `SqlConnection` on every call. Holds only the connection string; never holds an open connection. |
| `ProtectYouDbContext` | Infrastructure `Data/` | Scoped | Lightweight connection and transaction context (no change tracking). Exposes Dapper wrappers (`QueryAsync`, `QuerySingleOrDefaultAsync`, `QuerySingleAsync`, `ExecuteScalarAsync`, `ExecuteAsync`) that open the scope's connection when needed and attach the active transaction and cancellation token, so repositories never handle connections. Owns the scope's single connection, created and opened on first use, and is the **only** place transactions are begun, committed and rolled back. Rejects nested transactions. Commit or rollback always ends the transaction, even on failure. Throws instead of reopening if the connection is lost during a transaction. Throws `ObjectDisposedException` after disposal. Disposes the transaction (an uncommitted one rolls back) and the connection at the end of the scope. |
| `DatabaseMappingProfile` | Infrastructure `Mapping/` | Singleton (`IMapper`) | AutoMapper profile. Maps each Core entity to its internal `Db` row model and back. Enum properties are explicitly cast to and from `short`, so SMALLINT columns never store enum names. Registered once by `AddAutoMapper`. |
| Repositories (`User`, `Policy`, `Claim`, `ClaimHistory`, `ClaimPayment`, `Document`) | Interfaces in Application `Interfaces/Repositories/`, implementations in Infrastructure `Repositories/` | Scoped | Map a Core entity to its `Db` model, pass that model to Dapper, and map rows back to Core entities. Repository interfaces still return Core entities. The SQL text lives in one internal static class per table in Infrastructure `Queries/`. Commands run through the context's Dapper wrappers, so they share the scope's connection and active transaction. Persistence only; business rules belong in Application services. |
| `IUnitOfWork` / `UnitOfWork` | Interface in Application, implementation in Infrastructure `UnitOfWork/` | Scoped | The Application layer's entry point for transactional work. Exposes the six repositories (`Users`, `Policies`, `Claims`, `ClaimHistory`, `ClaimPayments`, `Documents`) and `BeginTransactionAsync`, `CommitAsync`, `RollbackAsync` and `HasActiveTransaction`, delegating to `ProtectYouDbContext`. Throws `InvalidOperationException` when beginning twice, or when committing or rolling back with no active transaction. |
| `DatabaseHealthCheck` | Infrastructure `Data/` | Per check | Opens its own connection and runs `SELECT 1;`. |

Because the repositories and the Unit of Work share the scoped `ProtectYouDbContext`, every repository call made while a transaction is active runs on the same connection and transaction. Repositories never open their own connections. The health check deliberately uses its own short-lived connection from the factory, so it never interferes with a request's transaction.

Repository behaviour worth knowing:

- **Mapping:** reads load a `Db` model and map it to a Core entity. Writes map the Core entity to a `Db` model and pass that model to Dapper. A missing row is returned as `null` before mapping. Enum filters (`GetByUserTypeAsync`, `GetClaimsByStatusAsync`, the completed-payment sum) pass the `short` value, not the enum.
- **Missing records:** `GetBy…` methods return `null` (single) or an empty list. `UpdateAsync` / `UpdateStatusAsync` return `false`.
- **Generated values:** `CreateAsync` generates the `Guid` key when it is empty. Database-generated values (`CreatedOn`, `UpdatedOn`, `ActionTakenOn`, `UploadedOn` in UTC, and `RowVersion`) are written back onto the entity.
- **Optimistic concurrency:** `ClaimRepository.UpdateAsync` updates only when the claim's `RowVersion` still matches, and returns `false` if another user changed it first. It updates only the mutable fields (status, adjuster, estimated liability, approved amount, repairer estimate, description); `ClaimNumber`, `ClaimedBy`, `PolicyId`, `ClaimedAmount`, `IncidentDate` and `CreatedOn` are never changed.
- **Enums** are stored as their `SMALLINT` values, never as names. The `Db` models use `short`; AutoMapper casts both ways.
- AutoMapper is **15.1.4**. Versions before 15.1.4 have high-severity denial-of-service advisories, and 16.x pulls .NET 10 libraries into this .NET 8 solution. 15.x is dual-licensed: without a license key it logs a warning and still maps. No key is stored in the repository. Set `AUTOMAPPER_LICENSE_KEY` if you have one. The `Db` models are `internal`, so the API project cannot reference them.
- **Exceptions:** database errors (for example a CHECK, foreign key or unique violation) surface as `SqlException`; repositories do not catch them.

Intended usage pattern (no application service uses it yet):

```csharp
await unitOfWork.BeginTransactionAsync(cancellationToken);
try
{
    await unitOfWork.Claims.UpdateAsync(claim, cancellationToken);
    await unitOfWork.ClaimHistory.CreateAsync(historyEntry, cancellationToken);
    await unitOfWork.CommitAsync(cancellationToken);
}
catch
{
    if (unitOfWork.HasActiveTransaction)
    {
        await unitOfWork.RollbackAsync(cancellationToken);
    }
    throw;
}
```

---

## Planned Functional Modules

All modules below are **(Planned)**. None are implemented yet.

| Module | Capability |
|---|---|
| **Claims dashboard** | Overview of the adjuster's workload |
| **Claim listing** | Search, filtering and server-side pagination of claims |
| **Claim details** | Full view of a single claim |
| **Claim status updates** | Move a claim through the validated lifecycle below |
| **Financial assessment and approval** | Record estimated liability and approve amounts |
| **Payment tracking** | Record payments and derive settled and remaining amounts |
| **Claim history** | Audit trail of meaningful business changes |
| **Document management (basic)** | Upload and associate documents with a claim |
| **Repairer communication tracking (basic)** | Record communication with partner repairers, scoped to a claim |

## Business Rules

These rules are defined in the engineering standards and must be enforced in the backend. Frontend checks are a convenience only. **None are implemented yet.**

### Claim lifecycle

| Current status | Allowed next status |
|---|---|
| Submitted | UnderReview |
| UnderReview | PendingInformation, Approved, PartiallyApproved, Rejected |
| PendingInformation | UnderReview |
| Approved | PartiallySettled, Settled |
| PartiallyApproved | PartiallySettled, Settled |
| PartiallySettled | Settled |
| Rejected | None (terminal) |
| Settled | None (terminal) |

### Financial amounts

| Amount | Meaning |
|---|---|
| `ClaimedAmount` | Original amount requested |
| `RepairerEstimateAmount` | Repairer's current estimate |
| `EstimatedLiability` | Adjuster's current assessment |
| `ApprovedAmount` | Formally approved amount |
| `SettledAmount` | Calculated from completed payments only |
| `RemainingAmount` | `ApprovedAmount - SettledAmount` |

Rules:

1. Estimated liability must be non-negative.
2. Approved amount cannot exceed estimated liability or the claimed amount.
3. Cumulative completed payments must not exceed the approved amount.
4. Pending and failed payments do not contribute to the settled amount.
5. Completed payments greater than zero but less than the approved amount mean **PartiallySettled**; equal to the approved amount means **Settled**.
6. Payment recording, settled-amount calculation and the resulting status update happen in one transaction.

### Approval status

- `ApprovedAmount` equal to `EstimatedLiability` gives **Approved**.
- `ApprovedAmount` lower than `EstimatedLiability` gives **PartiallyApproved**.

Approval status and payment settlement status are separate concepts.

### Audit history

Meaningful business changes are recorded in `ClaimHistory` with the action, previous value, new value, timestamp and acting user. Each claim update and its history entry are saved in the same transaction.

### Planned cross-cutting design

- **Multi-market:** market is a first-class dimension on `Claim` (currency, locale, claim-type availability). Single schema with a `MarketId` discriminator plus row-level filtering; adjusters are scoped to the markets they are licensed for.
- **No hard deletes:** claims are never deleted; `Rejected` and `Settled` are terminal statuses.
- **Concurrency:** optimistic concurrency via `rowversion`.
- **Error handling:** centralized exception handling; no stack traces, SQL or internal details in responses.

## Scope

Out of scope unless explicitly approved:

- Customer-facing claim submission.
- Authentication and authorization. Adjuster identity will be stubbed.
- Real payment gateway integration. Payments are recorded, not processed.
- External repairer portal.
- Real email or SMS integration.
- Fraud detection and AI-based claim assessment.
- Microservices architecture.
- Complex workflow engines.

Other simplifications:

- **Document storage:** local disk outside any publicly served folder, with server-generated file names and validated file type and size.
- **Real-time push:** none (no SignalR).
- **Full i18n:** market config exists in the model, but the UI ships in English.

---

## API Documentation

> **Placeholder.** No business endpoints are implemented yet.

### Implemented

| Method | Path | Purpose | Responses |
|---|---|---|---|
| GET | `/health` | Database connectivity check (runs `SELECT 1;` with Dapper) | `200` when healthy, `503` when unhealthy |

Example body:

```json
{ "status": "Healthy", "checks": [ { "name": "database", "status": "Healthy", "description": "Database connection succeeded." } ] }
```

When the check fails, the description is the fixed text `Database connection failed.`. The exception is not included in the response.

### Planned contract

- REST over JSON, versioned at `/api/v1`.
- Candidate resources: `/claims`, `/claims/{id}`, `/claims/{id}/status`, `/claims/{id}/documents`. Endpoints for financial assessment, payments, history and repairer communication are still to be defined.
- Status changes are a **transition command**, not a `PATCH` of a status field; the server validates legality.
- Server-side pagination, search and filtering on `/claims`.
- DTOs only; database entities are never exposed directly.
- Status codes: `400` invalid request, `404` not found, `409` business rule or state conflict (e.g. an illegal transition), `500` unexpected error.
- Errors as RFC 7807 `ProblemDetails`.
- OpenAPI document served by Swagger UI at `/swagger` in Development.

## Database Design

Six tables in the `dbo` schema, created by the scripts in `database/` in this order (each depends only on earlier ones). No seed data exists yet.

| # | Table | Key columns and relationships | Constraints and indexes |
|---|---|---|---|
| 1 | `[User]` | `UserId` PK; `Email` unique; `UserType` (1 Claimant, 2 Adjuster, 3 PartnerRepairer) | `CK_User_UserType` |
| 2 | `Policy` | `PolicyId` PK; `PolicyNumber` unique; `UserId` → `User`; `StartDate`/`EndDate` (`DATE`); `CoverageAmount`; `CurrencyCode CHAR(3)`; `PolicyStatus` (1 Active, 2 Expired, 3 Cancelled) | `CoverageAmount >= 0`, `EndDate >= StartDate`, status range; `IX_Policy_UserId` |
| 3 | `Claim` | `ClaimId` PK; `ClaimNumber` unique; `ClaimedBy`, `AdjusterId` → `User`; `PolicyId` → `Policy`; `Status` (1–8, see Claim lifecycle); amounts; `IncidentDate DATE`; `CreatedOn`/`UpdatedOn`; `RowVersion ROWVERSION` | `ClaimedAmount > 0`, `EstimatedLiability >= 0`, `ApprovedAmount`/`RepairerEstimateAmount >= 0` when present, `ApprovedAmount <= EstimatedLiability`, `ApprovedAmount <= ClaimedAmount`, status range; indexes on `PolicyId`, `ClaimedBy`, `AdjusterId`, `Status` |
| 4 | `ClaimHistory` | `ClaimHistoryId` PK; `ClaimId` → `Claim`; `ActionTakenBy` → `User` (nullable); `FieldName` (1 Status, 2 AdjusterId, 3 EstimatedLiability, 4 ApprovedAmount, 5 RepairerEstimateAmount, 6 Description); `OldValue`/`NewValue`; `ActionTakenOn` defaults to `SYSUTCDATETIME()` | Field range; `IX_ClaimHistory_ClaimId_ActionTakenOn` |
| 5 | `ClaimPayment` | `PaymentId` PK; `ClaimId` → `Claim`; `Amount`; `PaymentStatus` (1 Pending, 2 Completed, 3 Failed); `PaymentDate`; `PaymentReference`; `CreatedOn` defaults to `SYSUTCDATETIME()` | `Amount > 0`, status range; `IX_ClaimPayment_ClaimId` including `PaymentStatus` and `Amount` (covers the completed-amount sum) |
| 6 | `Document` | `DocumentId` PK; `ClaimId` → `Claim`; `UploadedBy` → `User`; file name, stored name, content type, `FileSize BIGINT`, storage path; `UploadedOn` defaults to `SYSUTCDATETIME()` | `FileSize >= 0`; `IX_Document_ClaimId` |

Conventions: `UNIQUEIDENTIFIER` keys, `DECIMAL(18,2)` money, `SMALLINT` enums, `DATETIME2` timestamps (UTC), `DATE` date-only values, `NVARCHAR` text. All constraints are explicitly named. Foreign keys use the default `NO ACTION` (no cascades). Every script can be re-run safely: each table and index is created only if missing.

Not enforced by the database (belongs to Application services, inside a transaction): claim status transitions, approval status, and the cumulative rule that completed payments must not exceed `ApprovedAmount`.

Indexes are deliberately not added on `User.UserType` (small table, low selectivity) or on `ClaimHistory.ActionTakenBy` and `Document.UploadedBy` (no query filters by them, and users are never deleted).

Not implemented (out of this task's scope): repairer communication, market reference data, and a separate repairer organisation table.

## Setup Instructions

> **Placeholder.** Frontend steps will be added as they are implemented.

What works today:

### Prerequisites

- Windows (LocalDB is Windows-only)
- .NET SDK capable of targeting .NET 8 (verified with SDK 9.0.301)
- SQL Server: a default instance on `localhost`, or LocalDB (`MSSQLLocalDB`) for Development. Both use Windows authentication. A database named `ProtectYou` must exist.
- `sqlcmd` (or SSMS / Azure Data Studio) to run the schema scripts.
- Node.js and Angular CLI (Planned, not yet used)

### Database connection

The API reads `ConnectionStrings:DefaultConnection`:

| Source | Value |
|---|---|
| `src/ProtectYou.API/appsettings.json` | `Server=localhost;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;` |
| `src/ProtectYou.API/appsettings.Development.json` (overrides in Development) | `Server=(localdb)\MSSQLLocalDB;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;` |
| Environment variable (overrides both) | `ConnectionStrings__DefaultConnection` |

Both committed values use Windows authentication and contain no credentials. Any connection string that needs a password must go in an environment variable or user secrets, never in `appsettings*.json`. The API fails at startup with a clear message if the setting is missing.

### Create the schema

Run the scripts in number order against the `ProtectYou` database. The scripts contain no `USE` statement, so the target database must be selected when running them (`-d ProtectYou`). This example targets LocalDB:

```powershell
Get-ChildItem database\*.sql | Sort-Object Name | ForEach-Object {
    sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -b -d ProtectYou -i $_.FullName
}
```

### Build and test

```powershell
dotnet build ProtectYou.sln
dotnet test ProtectYou.sln
```

The integration tests need a SQL Server instance. By default they use LocalDB (`(localdb)\MSSQLLocalDB`); set `PROTECTYOU_TEST_SQLSERVER` to a server connection string (without a database) to use another server. Each run creates a uniquely named `ProtectYou_IntegrationTests_<guid>` database, runs the `database/` scripts twice (to prove they are re-runnable) and drops the database at the end. They never touch the `ProtectYou` database. To run only the unit tests:

```powershell
dotnet test ProtectYou.sln --filter "Category!=Integration"
```

### Run the API

```powershell
dotnet run --project src/ProtectYou.API --launch-profile https
```

Swagger UI: `https://localhost:7097/swagger` (HTTP profile: `http://localhost:5239/swagger`). Database check: `GET /health`.

## Known Limitations

> **Placeholder.** Will be expanded as implementation progresses.

- No application services, business workflows, business endpoints or frontend yet. Status transitions, approval status and the cumulative payment limit are therefore **not enforced anywhere yet**; only the single-row CHECK constraints are.
- The schema scripts have been run only against the throwaway integration-test databases. They have **not** yet been run against the `ProtectYou` database itself (see Create the schema).
- No seed data.
- Claim list queries (`GetClaimsByAdjusterAsync`, `GetClaimsByStatusAsync`) are not paginated. Server-side pagination, search and filtering will be added with the claim list feature.
- Database errors surface as `SqlException`, including unique violations (for example a duplicate claim number) that the API should eventually turn into `409`. Outside Development, ASP.NET Core returns a bare `500` with no details, so SQL details do not reach clients, but there is no consistent error response yet.
- Random `Guid` (`NEWID`-style) clustered primary keys cause index fragmentation at scale. This is acceptable for the assessment's data volumes.
- The `/health` endpoint has been verified as healthy against LocalDB in Development. The failure response (`503`) has not yet been observed against an unreachable server.
- The test project uses the xUnit template's package versions (xUnit 2.5.3), which pull in `System.Net.Http` 4.3.0 and `System.Text.RegularExpressions` 4.3.0, both flagged with High-severity advisories. They are test-only and not shipped with the API; upgrading the test packages is pending.
- Centralized exception handling middleware is not implemented yet.
- LocalDB-based setup is Windows-only.

## Assumptions

Recorded because the brief is deliberately underspecified. These were inferred, not specified.

- An adjuster works a caseload scoped to the markets they're licensed for; they do not see global claim volume.
- Repairer communication is claim-scoped. There is no standalone inbox.
- Documents are immutable once attached; corrections mean attaching a new version.
- Claims are never deleted. `Rejected` and `Settled` are terminal statuses.
- Concurrent edits by multiple adjusters on one claim are realistic and handled with optimistic concurrency, not last-write-wins.
- Every foreign key column is `NOT NULL` except `ClaimHistory.ActionTakenBy`, because the approved schema marks only that one as nullable. This means every claim must have an adjuster (`AdjusterId`) when it is created.
- The numeric values of `PolicyStatus` (Active, Expired, Cancelled), `PaymentStatus` (Pending, Completed, Failed) and `ClaimHistoryField` were not specified and were chosen here. `ClaimStatus` values follow the lifecycle order. Persisted values must never be renumbered.
- `ClaimHistoryField` covers the claim fields that can change after creation. Payments and documents are recorded in their own tables, not as history entries.
- Creation timestamps are generated by the database in UTC (`SYSUTCDATETIME()`), not by the application.