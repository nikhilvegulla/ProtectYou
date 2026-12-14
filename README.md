# ProtectYou — Claims Workbench

**Stack:** ASP.NET Core (.NET 8) · Dapper · SQL Server · Angular 19

## Summary

### What it is

An adjuster-facing Claims Workbench for ProtectYou Insurance: a caseload of motor and property claims with status counts, outstanding exposure per currency and filters, and a claim page where the adjuster moves the claim through its lifecycle, assesses and approves amounts, records payments, and uploads documents. It is one ASP.NET Core API over SQL Server and one Angular 19 app, both run locally. Repairer communication, authentication and markets are not built (see Known gaps).

### How to run locally

**Prerequisites:** .NET 8 SDK (a 9.x SDK can also build `net8.0`, but running the API and the tests needs the .NET 8 runtime), Node.js 20 or 22, SQL Server (Windows) or Docker (any OS), and `sqlcmd`. Details in [Prerequisites](#prerequisites).

**One-time:** trust the .NET development certificate used by the API's `https` profile: `dotnet dev-certs https --trust` (Windows and macOS). On Linux, where `--trust` is not supported by every distribution, use the `http` profile instead, as described in [macOS and Linux: SQL Server in Docker](#macos-and-linux-sql-server-in-docker).

**Windows** (SQL Server on `localhost`; details in [Setup Instructions](#setup-instructions)).

Terminal 1 — database and API (`dotnet run` keeps running):

```powershell
sqlcmd -S localhost -E -C -b -i database\setup\ProtectYou_Setup.sql   # database, tables, demo data
dotnet run --project src/ProtectYou.API --launch-profile https           # API on https://localhost:7097
```

LocalDB instead: in the same terminal, before `dotnet run`, run `$env:ConnectionStrings__DefaultConnection = "Server=(localdb)\MSSQLLocalDB;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;"` and create the database with `sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -b -i database\setup\ProtectYou_Setup.sql`.

Terminal 2 — frontend:

```powershell
cd src/ProtectYou.Web; npm install; npm start                             # app on http://localhost:4200
```

**macOS or Linux** (SQL Server in Docker; details in [macOS and Linux: SQL Server in Docker](#macos-and-linux-sql-server-in-docker)).

Terminal 1 — database and API:

```bash
cp .env.example .env          # set MSSQL_SA_PASSWORD
docker compose up -d          # SQL Server 2022 + one-shot setup (database, tables, demo data)
export ConnectionStrings__DefaultConnection="Server=localhost,14333;Database=ProtectYou;User Id=sa;Password=<your MSSQL_SA_PASSWORD>;TrustServerCertificate=True;"
dotnet run --project src/ProtectYou.API --launch-profile https
```

Terminal 2 — frontend:

```bash
cd src/ProtectYou.Web && npm install && npm start
```

**Then open:**

- the app: `http://localhost:4200`
- Swagger: `https://localhost:7097/swagger`
- the health check: `https://localhost:7097/health`

### Demo walkthrough (5 minutes)

A route through the demo data from the setup script, using only the claims prepared in the [demo-data table](#create-the-database-one-file-with-demo-data). The steps change the data; to start again, drop the database and re-run the setup script (see the same section). Amounts are shown in each claim's policy currency.

1. **Caseload** (`http://localhost:4200` opens it). *Expected:* the "Caseload overview" cards show All claims (12 on a fresh database) and the stages Awaiting triage, Under review, Pending information, Awaiting settlement and Closed. Clicking a stage filters the list and marks the card as selected; clicking it again clears the filter. The claim number, status and incident-date filters narrow the list, and the counts follow the claim number and dates. "Outstanding exposure" shows one row per currency (six currencies in the demo data), never added across currencies.
2. **`CLM-2026-0001`** (Submitted): open it with View, choose **Update status**. *Expected:* the only status offered is Under review; after saving, the badge shows Under review and the newest history entry records Submitted → UnderReview.
3. **`CLM-2026-0005`** (Under review, claimed 3,100, estimated liability 2,900, nothing approved): choose **Edit assessment**, set the estimated liability to 3,000 and the repairer estimate to 2,950, and save. Then choose **Partially approve**, enter 2,500 (it must be below the estimated liability) and confirm. *Expected:* the financial summary shows the new figures; after the approval the status is Partially approved, the assessment and approval actions disappear, and **Record payment** becomes available.
4. **`CLM-2026-0007`** (Approved, approved amount 5,400, nothing paid): choose **Record payment**. The amount is prefilled with the remaining 5,400; change it to 2,000, choose Completed and confirm. *Expected:* the status becomes Partially settled, total paid is 2,000 and remaining 3,400, the payment is listed, and the history's newest entry records Approved → PartiallySettled. A completed payment of the full 5,400 would make it Settled instead.
5. **Documents** (any claim): under "Upload a document", choose a PDF of at most 10 MB and select **Upload**. *Expected:* a progress bar, then "<file name> was uploaded." and the file in the list; **Download** saves it. (The demo data's own documents have metadata but no files, so downloading one of those shows a warning instead.)
6. **`CLM-2026-0012`** (Rejected, terminal). *Expected:* no Update status, Edit assessment or approval actions; **Record payment** is disabled with "Payments cannot be recorded against a rejected claim." Documents can still be uploaded: no status rule applies to them.

### Key design decisions

Each links to a short Architecture Decision Record; the index is [docs/adr/](docs/adr/README.md).

- **Modular monolith, lightweight Clean Architecture:** one deployable with four projects; simple to run and change, but no independent scaling ([ADR 0001](docs/adr/0001-modular-monolith.md)).
- **Dapper with hand-written SQL:** caseload queries and indexes stay visible; schema scripts and concurrency are written by hand, with no migrations ([ADR 0002](docs/adr/0002-dapper-hand-written-sql.md)). The resulting schema, with an ER diagram, is in [docs/database-schema.md](docs/database-schema.md).
- **SQL Server:** relational integrity, transactions, `ROWVERSION` and snapshot reads; Windows uses a local instance or LocalDB, macOS and Linux a Docker container ([ADR 0003](docs/adr/0003-sql-server.md)).
- **Angular 19:** structure, typed forms and routing for a form- and route-heavy tool, at the cost of a heavier framework ([ADR 0004](docs/adr/0004-angular-19.md)).
- **Optimistic concurrency and idempotent payments:** `rowVersion` on every claim write and an `Idempotency-Key` on payments; clients must reload on conflict ([ADR 0005](docs/adr/0005-concurrency-and-idempotency.md)).
- **One error contract:** ProblemDetails with a stable `code`, and `503` with `Retry-After` for transient database errors; retries are the client's decision ([ADR 0006](docs/adr/0006-error-contract.md)).
- **Everything synchronous for now:** every write completes in its request; notifications, repairer messaging and file scanning would be the first async work ([ADR 0007](docs/adr/0007-sync-vs-async.md)).

### Known gaps

Ranked by how much they matter to an adjuster:

1. **No claim intake.** There is no endpoint or screen to create a claim (first notice of loss); every claim comes from the demo data.
2. **No authentication or per-adjuster caseload.** Everyone acts as one configured development adjuster and sees every claim; there is no adjuster filter.
3. **No repairer communication.** The brief names it; there is no table, API or screen.
4. **No information requests.** Moving a claim to Pending Information records only the status and an optional reason; nothing says what is missing or tracks its arrival.
5. **No market or claim-type model.** Currency comes from the policy; there is no market dimension or motor/property type, so exposure is shown per currency, not per market.
6. Smaller gaps: the caseload cannot be sorted, payments cannot be reversed, documents cannot be deleted, a rejection does not require a reason, and history entries with the same timestamp can appear in either order. The full list is in [Known Limitations](#known-limitations).

### What I would tackle next

1. **Claim intake (first notice of loss):** today no claim can enter the system except through the demo data.
2. **Authentication and role-based access:** every access rule, "my caseload" and the adjuster filter depend on knowing who the user is; only `DevelopmentUserContext` behind `IUserContext` needs replacing.
3. **Partner repairer assignment and messaging:** the last capability the brief names that is missing.
4. **Information requests in Pending Information:** the status exists, but the adjuster cannot say what is missing or see when it arrives.
5. **Markets and claim type:** the brief's six markets and two lines of business are not represented, and exposure would then be reported per market as well as per currency.

The full plan, in phases, is in [Future Scope (Roadmap)](#future-scope-roadmap).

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
| **Frontend** | Any, must be justified | Angular 19 |
| **Database** | Any, must be justified | SQL Server (LocalDB for local dev) |
| **Deployment** | No pipeline required | None — local only |
| **Runtime** | Must run locally | SQL Server on `localhost` or LocalDB |

---

## Technology Stack

| Layer | Technology | Status |
|---|---|---|
| Runtime / target framework | .NET 8 (`net8.0`) | In place |
| Web API | ASP.NET Core Web API (controllers) | In place: `/health` and the claim endpoints listed under [API Documentation](#api-documentation) |
| API documentation | Swashbuckle.AspNetCore 6.6.2 (Swagger / OpenAPI) | In place |
| Data access | Dapper 2.1.100, AutoMapper 15.1.4 | In place: `ProtectYouDbContext`, database models, six repositories and Unit of Work |
| SQL Server driver | Microsoft.Data.SqlClient 7.1.2 | In place: connection factory |
| Configuration / DI / health checks | Microsoft.Extensions.Configuration.Abstractions 8.0.0, DependencyInjection.Abstractions 8.0.2, Diagnostics.HealthChecks.Abstractions 8.0.34 | In place (Infrastructure). Application references only DependencyInjection.Abstractions 8.0.2, for `AddApplication()` |
| Tests | xUnit 2.5.3, Microsoft.NET.Test.Sdk 17.8.0, Microsoft.AspNetCore.Mvc.Testing 8.0.34 (API tests only) | In place: Application unit tests, Infrastructure unit and SQL Server integration tests, API tests with `WebApplicationFactory` |
| Database | SQL Server (`localhost`; LocalDB also works via the connection string) | Schema scripts in `database/` |
| Frontend | Angular 19.2, TypeScript strict, Karma/Jasmine | In place: `src/ProtectYou.Web/` |

### Why ASP.NET Core

Permitted by the brief and a strong fit for this domain. The claims domain is transactional and relational, and ASP.NET Core's model binding, validation and `ProblemDetails` support give a consistent error contract out of the box.

### Why Dapper (rather than EF Core)

Dapper keeps SQL explicit. The caseload view is a filter-heavy query problem (status, market, adjuster, date range, value), and hand-written SQL makes the indexes and query shape visible and reviewable. Trade-off accepted: no migrations or change tracking. Schema scripts and concurrency handling must be written by hand.

### Why SQL Server

- **The data is relational and integrity matters.** Claims, policies, adjusters, repairers, documents and status history form a graph of foreign keys. Status transitions and assignment changes need real transactions and constraints.
- **Filtering and reporting are first-class.** The caseload view is a SQL problem, with indexes.
- **Optimistic concurrency.** `rowversion` columns support safe concurrent edits by multiple adjusters.
- **Zero-install locally.** LocalDB ships with Visual Studio's data workload or the SQL Server Express installer. No Docker or service to manage.

Trade-off accepted: LocalDB is Windows-only and single-user. Pointing at a full SQL Server instance only requires a different connection string; on macOS and Linux that instance is the SQL Server container in `docker-compose.yml`.

### Why Angular 19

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
├── docker-compose.yml             SQL Server 2022 + one-shot setup, for macOS/Linux (password from .env)
├── .env.example                   Placeholder for MSSQL_SA_PASSWORD; copy to .env (git-ignored)
├── .cursor/
│   ├── rules/engineering-standards.mdc
│   └── skills/protectyou-engineering-standards/SKILL.md
├── database/                      001_Create_User.sql … 010_Enable_Snapshot_Isolation.sql (run in number order)
│   └── setup/                     ProtectYou_Setup.sql: one-file local setup (database + all tables + demo data)
├── docs/
│   ├── AI-WORKING-JOURNAL.md
│   ├── database-schema.md         Current schema: ER diagram, every table, column, constraint, index and enum value
│   └── adr/                       Architecture Decision Records 0001–0007 and an index
├── src/
│   ├── ProtectYou.API/
│   │   ├── Controllers/           ClaimsController (list, counts, exposure, details, status, assessment, approval, history),
│   │   │                          ClaimPaymentsController, ClaimDocumentsController, and ClaimsControllerBase (shared error mapping)
│   │   ├── Identity/              DevelopmentUserContext + DevelopmentUserOptions (configured development user)
│   │   ├── Middleware/            GlobalExceptionHandler (unhandled exceptions to ProblemDetails)
│   │   ├── Extensions/            HealthCheckExtensions, IdentityExtensions, ErrorHandlingExtensions
│   │   └── Program.cs             Composition root; also declares `public partial class Program` for tests
│   ├── ProtectYou.Application/
│   │   ├── Interfaces/            IUnitOfWork, IUserContext, IDocumentStorage
│   │   │   ├── Repositories/      IUserRepository, IPolicyRepository, IClaimRepository,
│   │   │   │                      IClaimHistoryRepository, IClaimPaymentRepository, IDocumentRepository
│   │   │   └── Services/          IClaimService, IClaimDetailsService, IClaimStatusService,
│   │   │                          IClaimFinancialService, IClaimPaymentService, IClaimDocumentService
│   │   ├── Rules/                 ClaimStatusTransitions (lifecycle matrix, manually settable statuses), ClaimStatusRequirements
│   │   │                          (amount conditions per status), ClaimSettlement (settled/remaining amounts,
│   │   │                          settlement status), ClaimFinancialRules (assessable/payable statuses, approval status),
│   │   │                          ClaimStatusInvariant (last check before a derived status is saved)
│   │   ├── Services/              Service implementations only: ClaimService (list, counts, exposure), ClaimDetailsService
│   │   │                          (details, history), ClaimStatusService, ClaimFinancialService (assessment, approval),
│   │   │                          ClaimPaymentService (record, list, payment status), ClaimDocumentService
│   │   ├── Common/                Internal workflow helpers: UnitOfWorkTransactions (run in one transaction),
│   │   │                          ActingAdjuster (current-user check), ClaimHistoryEntries (audit entry format)
│   │   ├── Errors/                ClaimErrors (the ServiceError for each code)
│   │   ├── Mappings/              ClaimMappings (entities to response DTOs)
│   │   ├── DTOs/                  List: ClaimListQuery, ClaimListCriteria, ClaimListItem, PagedResult<T>
│   │   │                          Details: ClaimDetails, ClaimUserSummary, ClaimPolicySummary, ClaimPaymentSummary,
│   │   │                          ClaimPaymentItem, ClaimDocumentItem, ClaimHistoryItem
│   │   │                          Status: UpdateClaimStatusRequest, ClaimStatusUpdateResult
│   │   │                          Financial: UpdateFinancialAssessmentRequest, ClaimFinancialAssessmentResult,
│   │   │                          ApproveClaimRequest, ClaimApprovalResult
│   │   │                          Payments: RecordPaymentRequest, RecordPaymentResult, ClaimPaymentHistory
│   │   │                          Results: ServiceResult<T>, ServiceResultStatus, ServiceError, ServiceErrorCodes
│   │   ├── Validators/            ClaimListQueryValidator, UpdateClaimStatusRequestValidator,
│   │   │                          UpdateFinancialAssessmentRequestValidator, ApproveClaimRequestValidator,
│   │   │                          RecordPaymentRequestValidator, ValidationErrorBuilder (shared checks)
│   │   └── Extensions/            ServiceCollectionExtensions (AddApplication)
│   ├── ProtectYou.Core/
│   │   ├── Entities/              User, Policy, Claim, ClaimHistory, ClaimPayment, Document
│   │   ├── Enums/                 UserType, PolicyStatus, ClaimStatus, PaymentStatus, ClaimHistoryField
│   │   └── Constants/
│   ├── ProtectYou.Infrastructure/
│   │   ├── Data/                  IDbConnectionFactory, SqlConnectionFactory, ProtectYouDbContext, DatabaseHealthCheck
│   │   ├── Models/                Internal row types: DbUser, DbPolicy, DbClaim, DbClaimHistory,
│   │   │                          DbClaimPayment, DbDocument, DbClaimListItem (claim-list projection)
│   │   ├── Mapping/               DatabaseMappingProfile (Core entity ↔ Db model, Db row → list DTO, enums as SMALLINT)
│   │   ├── Queries/               SQL text as constants: UserQueries, PolicyQueries, ClaimQueries,
│   │   │                          ClaimHistoryQueries, ClaimPaymentQueries, DocumentQueries
│   │   ├── Repositories/          Dapper implementations of the six repository interfaces
│   │   ├── UnitOfWork/            UnitOfWork
│   │   ├── Storage/               LocalDocumentStorage (IDocumentStorage on the local disk)
│   │   └── Extensions/            ServiceCollectionExtensions (AddInfrastructure)
│   └── ProtectYou.Web/            Angular 19 frontend (see Frontend structure below)
└── tests/
    ├── ProtectYou.Application.Tests/  Rules, validators, services, results and AddApplication tests (no database)
    │   └── Fakes/                 FakeClaimRepository
    ├── ProtectYou.Infrastructure.Tests/
    │   ├── Fakes/                 In-memory ADO.NET fakes for unit tests
    │   └── Integration/           SQL Server tests (schema, repositories, Unit of Work, claim search,
    │                              claim details and status-change workflow)
    └── ProtectYou.API.Tests/          WebApplicationFactory tests of the real API against a throwaway SQL Server database
```


### Frontend structure

`src/ProtectYou.Web/` is an Angular 19 CLI project (standalone components, strict TypeScript and strict templates, SCSS, Karma and Jasmine). It has two routed pages: the claims caseload and claim details with its workflow actions, payments and documents.

```
src/ProtectYou.Web/
├── proxy.conf.json                Dev server: forwards /api to https://localhost:7097 (the API has no CORS policy)
└── src/
    ├── environments/              environment.ts (production), environment.development.ts: apiBaseUrl = /api/v1
    ├── styles.scss                Design tokens, base typography, focus style, reduced motion
    └── app/
        ├── app.config.ts          provideRouter, provideHttpClient(withInterceptors([errorInterceptor]))
        ├── app.routes.ts          Lazy routes: "" redirects to /claims, "claims" caseload, "claims/:claimId" details, "**" not found
        ├── layouts/app-shell/     Skip link, header, labelled navigation, <main> with the router outlet
        ├── components/            claims/: caseload (claim-caseload-page, -summary, -exposure, -filters, -table, -pagination),
        │                          details (claim-details-page, claim-history-timeline, claim-status-action,
        │                          claim-assessment-action, claim-approval-action, claim-payments-panel,
        │                          claim-payments-table, claim-record-payment-action, claim-payment-status-action,
        │                          claim-documents-panel), claim-status-badge; shared/: action-dialog, page-notice;
        │                          not-found/not-found-page
        ├── models/                DTOs and enums mirroring the backend contract, by entity:
        │                          claim/, payment/, policy/, user/, document/, common/ (PagedResultDto,
        │                          ProblemDetailsDto, ApiError, ApiErrorCode, LoadState); caseload view models
        │                          (ClaimCaseloadQuery, ClaimStatusCounts, CaseloadSummaryCard)
        ├── services/              ApiService (abstract), ClaimService, PaymentService, DocumentService
        ├── interceptors/          errorInterceptor (functional)
        └── pipes/                 claimStatusLabel, paymentStatusLabel, money, apiTimestamp
```

- **`ApiService`** is an abstract class with `inject(HttpClient)`, the base URL from `environment.apiBaseUrl`, and protected typed `get`, `post` and `put` methods (the only verbs the API uses), plus `postWithProgress` (uploads) and `getBlob` (downloads). It encodes route segments and has no entity logic or error handling.
- **`ClaimService`** covers list, status counts and exposure summary (see the caseload), details, status, financial assessment, approval and history; **`PaymentService`** covers payment history, recording (with a caller-supplied `Idempotency-Key`) and payment status changes. Every public method returns a typed `Observable<…Dto>`. **`DocumentService`** covers the document list, upload (multipart, with progress events) and download (as a `Blob`). There is no `UserService` because the API has no user endpoints.
- **`errorInterceptor`** turns every `HttpErrorResponse` into an `ApiError` (`status`, the backend `code` as sent, `title`, `detail`, `fieldErrors`, `traceId`, `retryAfterSeconds`, `isNetworkError`) and rethrows it. It never shows a message itself; status `0` becomes a network error, and a body that is not ProblemDetails still produces an `ApiError` with a generic title.
- **Models** follow the API's JSON exactly: camelCase properties, numeric enums with the backend values, dates as strings (`yyyy-MM-dd` for `DateOnly`), money as numbers, `rowVersion` as the backend's base64 string, optional values as `T | null`.

### Claims caseload (frontend)

The first frontend feature (`/claims`, the landing page) is the adjuster's daily worklist. It uses `GET /api/v1/claims`, `GET /api/v1/claims/status-counts` and `GET /api/v1/claims/exposure-summary`. It makes no claim about markets: there is no market model, so the page describes the list as all motor and property claims.

| Part | Behaviour |
|---|---|
| Overview cards | All claims; Awaiting triage (Submitted); Under review (UnderReview); Pending information (PendingInformation); Awaiting settlement (Approved, PartiallyApproved, PartiallySettled); Closed (Settled, Rejected). Every status belongs to exactly one stage. The counts come from one `GET /api/v1/claims/status-counts` request, so they cover the whole filtered dataset, not the visible page; grouped cards add real per-status counts. Counts follow the claim-number and incident-date filters but not the status filter, so every stage stays visible. The three single-status cards filter the list (back to page 1); the selected card is highlighted, marked `aria-pressed` and labelled "Filtering · select to clear", and selecting it again clears the filter. Grouped cards are not clickable because the API filters by one status. |
| Outstanding exposure | Below the overview cards, one row per policy currency: open claims (every status except Settled and Rejected), their total estimated liability, and the approved-but-unpaid amount (approved amount minus completed payments, for Approved, PartiallyApproved and PartiallySettled claims). Each amount is formatted in its own currency with the `money` pipe; currencies are never added together. It comes from one `GET /api/v1/claims/exposure-summary` request on the same filters as the counts, and reloads only when the claim-number or date filters change. It has its own loading message, error message with "Retry exposure", and empty message ("No open claims match these filters"), so a failure never hides the counts or the list. |
| Filters | Claim number search (contains, trimmed, at most 50 characters), status, incident date from/to. Applied automatically 300 ms after the last change; a "to" date before the "from" date is flagged and not applied. "Clear filters" resets them. |
| Table | Focused on identifying claims and prioritising work: claim number and opened date, claimant, policy number and currency, incident date, adjuster, status badge (text plus colour; Settled is solid dark green so finished claims stand out), claimed amount and estimated liability (both in the policy's currency, which comes from `Policy.CurrencyCode` and is reliable), and a View link to `/claims/{claimId}`. Approved amount, repairer estimate, total paid and remaining approved balance are deliberately not in the caseload; they belong on the claim details page, and `GET /api/v1/claims/{claimId}` already returns them (`approvedAmount`, `repairerEstimateAmount`, `paymentSummary.settledAmount`, `paymentSummary.remainingAmount`). The list API still returns `approvedAmount`, unchanged. Amount columns are right-aligned with tabular digits and fixed widths; the name columns take the remaining width. Order is the API's fixed order, newest first. |
| Money | The `money` pipe formats amounts with `Intl.NumberFormat` in the `currencyCode` returned for that claim (two decimals, locale grouping; for example `£4,200.00`, `A$18,500.00`, `SGD 3,100.00`). The authoritative currency is `Policy.CurrencyCode` (`CHAR(3) NOT NULL`), reached through `Claim.PolicyId` (`NOT NULL` foreign key); claims have no currency of their own. No currency is assumed: if the code is missing or not a valid ISO 4217 code, the amount is shown as a plain number. Missing names, policy number or currency show a dash (announced as "not available" to screen readers), and a neutral notice above the table counts the affected claims on the page. |
| Pagination | Server-side, using the API's `totalCount` and `totalPages`: First, Previous, Next, Last (disabled at the ends), "Showing 26–50 of 60 claims", rows per page 10, 25 or 50 (default 25). Any filter or stage change and any page-size change returns to page 1. |
| States | Skeleton rows while loading; an error panel with the API's title, detail and `traceId` and a "Try again" button; separate empty states for "no claims at all", "no claims match these filters" (with Clear filters) and "page past the end" (with Go to the first page). The counts have their own error message and retry, so a failed count never hides the list. |
| URL | Filters and paging live in the query string (`/claims?claimStatus=2&claimNumber=CLM&pageNumber=2`), so a view can be bookmarked, reloaded and reached with Back. Typing replaces the history entry; paging and card selection add one. Malformed values in a hand-edited URL fall back to the defaults. |
| Accessibility | Landmarks, a `search` form with a label for every control, a `fieldset`/`legend` for the date range, a table with a caption, `scope` headers and a row header per claim, a keyboard-focusable scroll region for the table on narrow screens, and an `aria-live` region announcing "N claims found". |

Design decisions:
- **API extension (approved before coding).** The list returned only IDs for the adjuster, claimant and policy and no currency, so the table would have shown GUIDs and amounts with no currency across six markets. The list endpoint now also returns `adjusterName`, `claimantName`, `policyNumber` and `currencyCode` (see `GET /api/v1/claims`).
- **Adjuster filter deferred (deliberate MVP scope decision).** The API supports `adjusterId`, but there is no endpoint that lists adjusters, and adding one (with a `UserService`) only for this filter was ruled out. The caseload shows every claim with the adjuster's name in the table; filtering by adjuster is left for when authentication provides "my caseload".
- **Stage mapping.** Awaiting settlement includes PartiallySettled as well as Approved and PartiallyApproved, because a partly paid claim still has an approved amount outstanding and would otherwise belong to no stage.
- **Counts from one aggregate request.** The first version had no aggregate endpoint and made eight parallel single-row list requests (one per status) whenever the claim-number or date filters changed. `GET /api/v1/claims/status-counts` replaced them with one `GROUP BY` query, so a page load is two API requests: the list and the counts. Counts are re-fetched only when the claim-number or date filters change, not on paging or a stage selection.
- **Exposure by currency, never summed across currencies.** The brief asks what the system must know about outstanding liability exposure. The answer here is two figures per currency for the open claims: total estimated liability (what the open claims are expected to cost) and approved-but-unpaid (what has been committed but not yet paid). There is no exchange-rate data, so there is no single total in a reporting currency. A page load is now three API requests: the list, the counts and the exposure.
- **State:** signals for what the template reads, RxJS (`switchMap`, `combineLatest`, `distinctUntilChanged`) for loading, so a newer query cancels an older request. No state library.

### Claim details (frontend)

`/claims/:claimId` (the caseload's View link) is a read-only page built from one request, `GET /api/v1/claims/{claimId}`, through `ClaimService.getClaimById`. Components: `claim-details-page` (routed) and `claim-history-timeline`.

| Section | Shows |
|---|---|
| Header | Back to claims link, claim number, status badge (the caseload's badge component), opened and last-updated times |
| Claim overview | Claim number, status, incident date, date opened, description |
| Financial summary | Claimed amount, estimated liability, repairer estimate, approved amount, total paid (`paymentSummary.settledAmount`, completed payments only) and remaining approved balance (`paymentSummary.remainingAmount`). A value that does not exist yet is said in words ("Not received", "Not approved yet", "No approved amount") instead of showing 0. |
| Payments | Approved amount, total completed payments and remaining approved balance, then the payment history newest first (reference, amount, payment date, status), both from `GET /api/v1/claims/{claimId}/payments`. See Payments on claim details. |
| Claim history | A timeline, newest first: what changed, previous and new value (status badges for status changes, amounts in the claim currency, payment-status names), the reason when one was given, who acted, and when |
| People and policy | Claimant and adjuster (name, email link); policy number, name, coverage, currency and policy status |
| Documents | Upload (PDF, JPG or PNG up to 10 MB) and the list newest first: file name, type, size, upload date and uploader, with a Download button. See Documents on claim details. |

Design decisions:
- **Money:** every amount uses the `money` pipe with the policy's `currencyCode`, the same authoritative source as the caseload. If the policy is missing, amounts are plain numbers and a notice says so; no currency is assumed.
- **Timestamps:** the database stores UTC (`SYSUTCDATETIME()`), but the API serializes `DateTime` values without an offset (`"2026-11-24T14:30:00"`), which a browser would read as local time (5½ hours off in India). The new `apiTimestamp` pipe reads offset-less date-times as UTC, so times are shown correctly in the viewer's time zone. Date-only values (`incidentDate`) are not converted.
- **Names for user IDs:** history entries and documents carry only a user ID. The page names the claim's claimant and adjuster and shows anyone else as "Other user (first 8 characters of the ID)", because the details API returns no other names (see Known Limitations).
- **History order:** newest first, like the API. The timeline sorts by time (newest first) and keeps the API's order for entries with the same timestamp; an unreadable time goes last.
- **States:** a skeleton while loading; "Claim not found" for a `404` and for an ID the API rejects as malformed (`400`), with a link back; any other failure shows the API's title, detail and `traceId` with "Try again". The browser tab title becomes the claim number.
- **Not shown, because the data does not exist:** claim type (no column or API field) and repairer details (claims have no repairer; partner repairers appear only as document uploaders, by ID). Nothing is invented for them.
- **Shared code:** loading-state handling moved into one `toLoadState()` operator in `models/common/load-state.model.ts`, used by both pages (no behaviour change in the caseload).

#### Workflow actions on claim details

Actions appear only where the claim's state allows them; every section without an action stays read-only (people and policy, history). Documents have their own upload and download (see Documents on claim details). Payment actions are described in Payments on claim details below. There is no generic edit icon.

| Action | Where | Shown when | Endpoint | Behaviour |
|---|---|---|---|---|
| Update status | Claim overview | Submitted, UnderReview or PendingInformation | `POST /api/v1/claims/{claimId}/status` | Offers only the manual moves (Submitted → Under review; Under review → Pending information or Rejected; Pending information → Under review) as radio buttons, plus an optional reason (500 characters). Approval and settlement statuses are never offered. |
| Edit assessment (pencil icon) | Financial summary | UnderReview or PendingInformation | `PUT /api/v1/claims/{claimId}/financial-assessment` | Starts from the current estimated liability and repairer estimate. Client checks: liability required, both not negative, at most two decimal places. Says when an approved amount sets a floor for the liability. |
| Approve in full | Financial summary | UnderReview, liability above 0, liability not above the claimed amount | `POST /api/v1/claims/{claimId}/approval` | Approves exactly the estimated liability (status Approved). |
| Partially approve | Financial summary | UnderReview, liability above 0 | same | Amount above 0, below the liability and at most the claimed amount (status PartiallyApproved). |

Both approvals have a confirmation step: the dialog shows the amount, the liability, the resulting status (as a badge) and the reason, and nothing is sent until "Confirm approval".

How the actions work:
- **Eligibility mirrors the backend** in `models/claim/claim-workflow.model.ts` (`ClaimStatusTransitions`, `ClaimFinancialRules`). It only decides which buttons to show; the API validates every request and its answer is final. Client-side checks exist to give immediate feedback, never to replace the server's rules.
- **Dialogs** use one shared `app-action-dialog` built on the native `<dialog>` element (focus is trapped, Escape closes, focus returns to the button), and cannot be closed while a request is in flight. Submit buttons show "Saving…" and are disabled meanwhile.
- **Errors:** `400` validation messages appear under the matching field (`fieldErrorsFor` matches keys case-insensitively, including `$.field` paths); `409` business errors (`InvalidStatusTransition`, `AssessmentNotAllowed`, `FinancialAssessmentRequired`, `ApprovalAmountExceedsLimit`) appear in the dialog with the API's title and detail, and the dialog stays open. A `ConcurrencyConflict` adds "Reload claim", which closes the dialog, reloads the claim and says why.
- **Concurrency:** every request sends the claim's `rowVersion` from the loaded details.
- **After a success** the dialog closes, a dismissible message confirms the result ("Status changed to Pending information.", "Financial assessment saved.", "Claim partially approved.") and the claim is reloaded in place, without the loading skeleton, so the new status, figures, available actions and history entries appear.
- When no financial action is possible for a reason the adjuster can act on, the section says so (for example "Move the claim to Under review to assess or approve it.").
- **Not built:** repairer communication (no API).

#### Payments on claim details

The Payments section (`claim-payments-panel`) sits below the financial summary. It loads `GET /api/v1/claims/{claimId}/payments` and loads it again whenever the claim's `rowVersion` changes. Every payment write changes it, and the page reloads the claim after each action, so the financial summary, the payment totals and the payment history all refresh from the API after a success. While the new data loads, the current payments stay on screen.

| Action | Where | Enabled when | Endpoint | Behaviour |
|---|---|---|---|---|
| Record payment | Payments header | Claim Approved, PartiallyApproved or PartiallySettled with an approved amount above 0 | `POST /api/v1/claims/{claimId}/payments` | Amount (required, above 0, at most two decimal places; prefilled with the remaining approved balance), optional payment reference (100 characters) and payment status (Pending, Completed or Failed; Pending is preselected). No payment of any status may exceed the approved amount, and a Completed amount may also not exceed the remaining approved balance; both are stopped in the form. A confirmation step shows the amount, status, reference and whether it counts towards the total paid; nothing is sent until "Confirm payment". |
| Mark completed | Pending payment rows | The claim can receive payments and the amount fits in the remaining balance | `POST /api/v1/claims/{claimId}/payments/{paymentId}/status` | A dialog shows the payment and the remaining balance, with an optional new reference (blank keeps the current one) and an optional reason (300 characters); "Mark completed" sends it. |
| Mark failed | Pending payment rows | Always, for a Pending payment | same | As above; a failed payment does not count. |

- **Disabled, not hidden:** when the claim cannot take payments, "Record payment" is disabled and the reason is shown under the heading: not approved yet, rejected, or settled (paid in full). A disabled "Mark completed" gives its reason as a tooltip. Completed and Failed rows show "Final" and have no actions.
- **The claim's status comes from the API.** The frontend never works out PartiallySettled or Settled itself; the success message quotes the status the API returned ("Payment of £2,000.00 recorded as completed. The claim is now partially settled."). The client-side checks in `models/payment/payment-workflow.model.ts` mirror `ClaimFinancialRules` and `PaymentStatusTransitions` only to enable buttons and give early feedback; the API checks every request again inside its locked transaction.
- **Idempotency:** each distinct payment gets one `Idempotency-Key` (`crypto.randomUUID()`). Confirming the same payment again (for example after a network error, where the dialog says a retry is safe) reuses the key, so it is never recorded twice; changing the amount, status or reference creates a new key. A replayed answer is reported as "This payment had already been recorded, so nothing new was added."
- **Errors:** field errors appear under the field; `PaymentNotAllowed`, `PaymentLimitExceeded` and `InvalidPaymentStatusTransition` appear in the dialog with the API's message; `ConcurrencyConflict` offers "Reload claim". If the payment list fails to load, the section shows the error with "Try again"; an empty history says "No payments have been recorded for this claim."
- **Approved-amount limit:** no payment of any status may exceed the approved amount. The API enforces it for every caller (`409 PaymentLimitExceeded`), and the form checks it first for immediate feedback.
- **Rowversion:** both requests send the claim's `rowVersion` from the loaded details, and the remaining balance used for the form check comes from the same snapshot.

#### Documents on claim details

The Documents section (`claim-documents-panel`) loads `GET /api/v1/claims/{claimId}/documents` and loads it again after each upload (the current list stays on screen meanwhile). The claim details response still carries `documents`, but the page no longer reads them.

- **Upload:** a labelled file input (its `accept` limits the picker to PDF, JPG and PNG) with the hint "PDF, JPG or PNG, up to 10 MB.", the selected file's name and size, and an Upload button. Before anything is sent, the browser checks the extension and that the size is between 1 byte and 10 MB (`models/document/document-file.model.ts`); the message appears under the input and Upload stays disabled. The API repeats these checks and also checks the file's content, which the browser cannot.
- **Progress:** while uploading, the input and button are disabled, the button says "Uploading…" and a progress bar shows the percentage sent.
- **After an upload:** a dismissible message ("estimate.pdf was uploaded."), the input is cleared and the list reloads without a page reload.
- **Errors:** a rejected upload shows "The document was not uploaded." with the API's `file` message (for example "The file's content is not a valid PNG image, although its name says it is.") or the problem's detail; the file stays selected for another try. If the list fails to load, the section shows the error with "Try again"; an empty list says "No documents are attached to this claim."
- **Download:** each row has a Download button (its accessible name includes the file name). The file is fetched as a `Blob` through `DocumentService` and saved under its original name. A failure is reported in the section; `DocumentFileMissing` reads "… could not be downloaded. Its file is not in document storage." To keep error codes for binary requests, the error interceptor now reads a `Blob` error body as JSON ProblemDetails.
- No edit or delete, by design.

### Frontend engineering standards

The frontend follows section 7 of `.cursor/skills/protectyou-engineering-standards/SKILL.md` ("Angular Frontend Engineering Standards"), which the always-applied Cursor rule makes mandatory for frontend work. In summary:

| Area | Standard |
|---|---|
| Technology | Angular 19, TypeScript strict mode, standalone components, typed Reactive Forms, RxJS, signals for local UI state, SCSS. No NgRx or UI library without a documented reason. |
| Folder structure | `src/app/` has `components/`, `models/`, `services/`, `pipes/`, `interceptors/`, `guards/`, `layouts/`, each grouped by entity or feature inside (for example `components/claims/claim-list-page/`, `models/claim/claim-details.dto.ts`). Routed components use a `-page` suffix and are lazy-loaded. |
| Models | DTOs mirror the backend contract and are named `<backend name>Dto` (`ClaimDetailsDto`, `UpdateClaimStatusRequestDto`). Enums are numeric with the backend's values (the API returns numbers). Dates stay ISO strings; money is displayed as returned and never recalculated; `rowVersion` is sent back unchanged. |
| API access | An abstract `ApiService` wraps `HttpClient` (`inject()`, base URL from `environment.apiBaseUrl`, protected typed generic methods for the verbs actually used). `ClaimService`, `PaymentService`, `DocumentService` and `UserService` extend it, each created only when its backend endpoints exist. Components never call `HttpClient`. Every public service method declares an explicit `Observable<T>` return type; no `any`. |
| Components | Standalone, `OnPush`, `inject()`, signal inputs and outputs, `@if`/`@for`/`@switch` with `track` on stable IDs, `async` pipe, `toSignal` or `takeUntilDestroyed`. Explicit loading, error, empty and success states. No business logic in templates. |
| Errors | A functional error interceptor converts every HTTP error into a typed `ApiError` (status, preserved ProblemDetails `code`, title, detail, field errors, `traceId`, `Retry-After`) and rethrows it. No automatic toasts: components handle expected `400`/`404`/`409` errors in context. No authentication interceptor. |
| Payments | `PaymentService` sends an `Idempotency-Key` generated once per payment (`crypto.randomUUID()`) and reused when the same payment is confirmed again. |
| Local development | `apiBaseUrl` is `/api/v1`, forwarded by the Angular dev-server proxy to the API (`https://localhost:7097`), because the API has no CORS configuration. |
| Accessibility | Semantic HTML, a label for every control, keyboard navigation, `aria-live` for asynchronous messages, no status conveyed by colour alone. |
| Testing | Angular CLI defaults (Karma, Jasmine, `TestBed`): component tests, service tests with `HttpTestingController`, interceptor tests, form validation tests and component-level workflow tests (status change with `409` reload, payment with idempotent retry). Browser end-to-end tests are deferred (they need a new package). |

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
| **ProtectYou.API** | ASP.NET Core host: controllers (one per resource: claims, claim payments, claim documents; all on `api/v1/claims` and sharing one error mapping in `ClaimsControllerBase`), middleware, API configuration, Swagger/OpenAPI, dependency-injection composition root (`Program.cs`). |
| **ProtectYou.Application** | Use-case layer: service interfaces (`Interfaces/Services/`) and implementations (`Services/`), shared workflow helpers (`Common/`), error definitions (`Errors/`), entity-to-DTO mappings (`Mappings/`), DTOs, validators, application-level workflows and the claim business rules (`Rules/`: lifecycle matrix, amount requirements per status, settlement amounts). Defines the repository, unit-of-work and current-user interfaces that Infrastructure and the API implement. |
| **ProtectYou.Core** | Domain: entities, enums and domain constants. Has no project or infrastructure dependencies. |
| **ProtectYou.Infrastructure** | SQL Server integration: connection factory, Dapper repository implementations and DI registration for data access. |
| **ProtectYou.Application.Tests** | xUnit unit tests for the claim list (`ClaimListQueryValidator`, `ClaimService`, `PagedResult<T>`), the lifecycle matrix (all 11 allowed and all 53 other status pairs), the amount requirements, settlement calculations and settlement status, the assessable, approvable and payable statuses, the approval status, the status, assessment, approval and payment request validators (negative, zero and over-precise amounts), `ServiceResult<T>` and the `AddApplication()` registration lifetimes. Only the pure rules are unit-tested; the services are covered by the SQL Server integration tests in `ProtectYou.Infrastructure.Tests`. One hand-written fake (`FakeClaimRepository`); no mocking library. |
| **ProtectYou.Infrastructure.Tests** | xUnit tests. Unit tests cover `ProtectYouDbContext`, AutoMapper configuration, the Unit of Work, DI registration and repository SQL parameters (including the claim-search parameters and LIKE escaping) with in-memory fake ADO.NET objects. Integration tests (trait `Category=Integration`) create a throwaway SQL Server database, run the `database/` scripts and test the schema, every repository, Unit of Work transactions, claim search, and the claim services on real SQL Server: details (data scoping, settlement amounts), status change, financial assessment, approval, payments and the payment and history reads (ROWVERSION conflicts, rollback after a failed history insert, the payment limit, and the claim-row lock that serialises concurrent payments). |
| **ProtectYou.API.Tests** | xUnit tests that host the real API with `WebApplicationFactory<Program>` against a throwaway LocalDB database (the same `SqlServerDatabaseFixture` as the integration tests, linked in), with nothing replaced. They cover the claim list endpoint (routing, binding, filters, paging, the `200` response shape and `400` `ValidationProblemDetails`) and the assessment, approval, payment and history endpoints (one end-to-end flow checking every response shape, plus `400`, `404` and `409` with their error codes) and the status endpoint (financial statuses rejected with `400`, a manual transition returns `200`). Trait `Category=Integration`. The details endpoint has no API-level tests; it is checked manually against LocalDB. |

### Data access

| Piece | Location | Lifetime | Role |
|---|---|---|---|
| `IDbConnectionFactory` / `SqlConnectionFactory` | Infrastructure `Data/` | Singleton | Creates a **new, unopened** `SqlConnection` on every call. Holds only the connection string; never holds an open connection. |
| `ProtectYouDbContext` | Infrastructure `Data/` | Scoped | Lightweight connection and transaction context (no change tracking). Exposes Dapper wrappers (`QueryAsync`, `QuerySingleOrDefaultAsync`, `QuerySingleAsync`, `ExecuteScalarAsync`, `ExecuteAsync`) that open the scope's connection when needed and attach the active transaction and cancellation token, so repositories never handle connections. Owns the scope's single connection, created and opened on first use, and is the **only** place transactions are begun, committed and rolled back. Rejects nested transactions. Commit or rollback always ends the transaction, even on failure. Throws instead of reopening if the connection is lost during a transaction. Throws `ObjectDisposedException` after disposal. Disposes the transaction (an uncommitted one rolls back) and the connection at the end of the scope. |
| `DatabaseMappingProfile` | Infrastructure `Mapping/` | Configuration singleton; `IMapper` transient | AutoMapper profile. Maps each Core entity to its internal `Db` row model and back, and the internal `DbClaimListItem` row to the Application `ClaimListItem` DTO. Enum properties are explicitly cast to and from `short`, so SMALLINT columns never store enum names. Registered once by `AddAutoMapper`, which builds the mapping configuration once (singleton `IConfigurationProvider`) and registers `IMapper` as a cheap transient wrapper over it. AutoMapper 15 resolves `ILoggerFactory` from DI; the ASP.NET Core host provides it, and tests that build a bare `ServiceCollection` register `NullLoggerFactory`. |
| Repositories (`User`, `Policy`, `Claim`, `ClaimHistory`, `ClaimPayment`, `Document`) | Interfaces in Application `Interfaces/Repositories/`, implementations in Infrastructure `Repositories/` | Scoped | Map a Core entity to its `Db` model, pass that model to Dapper, and map rows back to Core entities. Repository interfaces return Core entities, except `IClaimRepository.SearchAsync`, which returns a `PagedResult<ClaimListItem>` read model. The SQL text lives in one internal static class per table in Infrastructure `Queries/`. Commands run through the context's Dapper wrappers, so they share the scope's connection and active transaction. Persistence only; business rules belong in Application services. |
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

Usage pattern (`ClaimStatusService` follows it; it also rolls back, rather than commits, when the result is a 404 or 409, and rolls back with `CancellationToken.None` so a cancelled request still cleans up):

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

## Functional Modules

| Module | Status | Backend | Frontend |
|---|---|---|---|
| **Caseload** (overview counts, filters, paginated list) | Built | `GET /api/v1/claims`, `GET /api/v1/claims/status-counts` | Caseload page (`/claims`) |
| **Claim details** | Built | `GET /api/v1/claims/{claimId}` | Claim details page (`/claims/{claimId}`) |
| **Claim status updates** (manual workflow moves) | Built | `POST …/status` | Update status action |
| **Financial assessment and approval** | Built | `PUT …/financial-assessment`, `POST …/approval` | Edit assessment, Approve in full, Partially approve |
| **Payment tracking** (record, complete or fail, settlement) | Built | `POST`/`GET …/payments`, `POST …/payments/{paymentId}/status` | Payments section |
| **Claim history** | Built | `GET …/history` (also in claim details) | History timeline |
| **Document management (basic)** | Built | `POST`/`GET …/documents`, `GET …/documents/{documentId}/download` | Documents section (upload, download) |
| **Outstanding liability exposure** (per currency) | Built | `GET /api/v1/claims/exposure-summary` | Outstanding exposure card on the caseload |
| **Repairer communication tracking** | Not built | — | — |
| **Authentication and per-adjuster caseloads** | Not built (a configured development user stands in) | — | — |
| **Markets and claim type (motor/property)** | Not built | — | — |

## Business Rules

These rules are defined in the engineering standards and must be enforced in the backend. Frontend checks are a convenience only.

**Implementation status:**

| Rule | Status |
|---|---|
| Claim lifecycle (transition matrix, terminal statuses) | **Enforced** by `ClaimStatusService` using `Application/Rules/ClaimStatusTransitions`. `POST …/status` accepts only the manual workflow statuses (UnderReview, PendingInformation, Rejected) |
| Approval status (Approved / PartiallyApproved must match the amounts) | **Set only** by the approval endpoint (`ClaimFinancialRules.GetApprovalStatus`); checked again as an invariant by `ClaimStatusInvariant` before the update (see below) |
| Settlement status (PartiallySettled / Settled must match completed payments) | **Set only** by the payment endpoint (`ClaimSettlement.GetSettlementStatus`) in the payment's transaction; checked again by `ClaimStatusInvariant` |
| Settled and remaining amounts | **Calculated** from completed payments only: `ClaimSettlement` (details and payment list) and the completed-payment SQL sum (payment recording) |
| Audit history | **Enforced** for status, estimated liability, repairer estimate and approved amount changes: claim update and history entries in one transaction |
| Estimated liability ≥ 0; repairer estimate ≥ 0 | **Validated** (`400`) and a database CHECK constraint |
| Approved > 0, ≤ estimated liability and ≤ claimed; liability assessed first | **Enforced** by `ClaimFinancialService` (`409`); the upper limits are also database CHECK constraints |
| Cumulative completed payments ≤ approved; payment, settlement status and history in one transaction | **Enforced** by `ClaimPaymentService`, with the claim row locked for the whole transaction (see `POST …/payments`) |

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

Moving to the same status (for example UnderReview → UnderReview) is not in the matrix and is rejected.

**Who sets which status** (a human decision, so the dedicated workflows cannot be bypassed):

| Status | Set by |
|---|---|
| UnderReview, PendingInformation, Rejected | `POST …/status` (manual workflow transitions: Submitted → UnderReview, UnderReview → PendingInformation or Rejected, PendingInformation → UnderReview) |
| Approved, PartiallyApproved | `POST …/approval` only, derived from the approved amount |
| PartiallySettled, Settled | `POST …/payments` only, derived from completed payments |
| Submitted | Only the initial status; never set by an endpoint |

`POST …/status` rejects any other requested status with `400` (keyed `NewStatus`, naming the endpoint to use), even when the stored amounts would support it.

**Status invariants.** The approval and payment workflows derive the status from the amounts, then `ClaimStatusInvariant` checks, before the update, that the move is in the lifecycle matrix and that the amounts satisfy the new status (`ClaimStatusRequirements`):

| Status | Requires |
|---|---|
| Approved | `ApprovedAmount` set, above zero and equal to `EstimatedLiability` |
| PartiallyApproved | `ApprovedAmount` set, above zero and below `EstimatedLiability` |
| PartiallySettled | Completed payments above zero and below `ApprovedAmount` |
| Settled | Completed payments equal to `ApprovedAmount` |

A failed invariant is a programming error, not a client error: it throws, the transaction rolls back and the API returns `500`.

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

### Payment lifecycle

| From | Allowed next |
|---|---|
| Pending | Completed, Failed (`POST …/payments/{paymentId}/status`) |
| Completed | None (terminal) |
| Failed | None (terminal) |

A payment is recorded as Pending, Completed or Failed. Nothing returns to Pending, and Completed and Failed never change: there is no business requirement yet for reversals or refunds, which would be recorded as new payments or a new status rather than by editing a final one. Completing a Pending payment is when its amount is checked against what remains of the approved amount (when recorded, a pending amount is only limited to the approved amount itself), adds it to the settled amount and may move the claim to PartiallySettled or Settled. Failing it changes no amounts.

### Approval status

- `ApprovedAmount` equal to `EstimatedLiability` gives **Approved**.
- `ApprovedAmount` lower than `EstimatedLiability` gives **PartiallyApproved**.

Approval status and payment settlement status are separate concepts.

### Audit history

Meaningful business changes are recorded in `ClaimHistory` with the action, previous value, new value, timestamp and acting user. Each claim update and its history entry are saved in the same transaction.

### Cross-cutting design

- **Multi-market (not built):** the intended design is a market dimension on `Claim` (currency, locale, claim-type availability) in a single schema with a `MarketId` discriminator and row-level filtering, with adjusters scoped to the markets they are licensed for. Today only the policy's currency varies; see [Known Limitation: Multi-Market Support](#known-limitation-multi-market-support).
- **No hard deletes:** claims are never deleted; `Rejected` and `Settled` are terminal statuses.
- **Concurrency:** optimistic concurrency via `rowversion`.
- **Error handling:** implemented, see Error handling under API Documentation.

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

- **Document storage:** local disk outside any publicly served folder, with server-generated file names and validated file type, size and content (implemented; see the document endpoints).
- **Real-time push:** none (no SignalR).
- **Full i18n:** none; the UI is in English and there is no market configuration. Amounts use the policy's currency.

---

## API Documentation

### Implemented

| Method | Path | Purpose | Responses |
|---|---|---|---|
| GET | `/health` | Database connectivity check (runs `SELECT 1;` with Dapper) | `200` when healthy, `503` when unhealthy |
| GET | `/api/v1/claims` | Paged, filtered claim list, newest first | `200` page, `400` `ValidationProblemDetails` |
| GET | `/api/v1/claims/status-counts` | Number of claims in each status for the list's filters (without status and paging), in one query | `200` counts, `400` `ValidationProblemDetails` |
| GET | `/api/v1/claims/exposure-summary` | Outstanding liability exposure of the open claims for the same filters as the status counts, one entry per policy currency, in one query | `200` exposure, `400` `ValidationProblemDetails` |
| GET | `/api/v1/claims/{claimId}` | One claim with claimant, adjuster, policy, payment summary, documents and history | `200` details, `400` invalid ID, `404` not found |
| POST | `/api/v1/claims/{claimId}/status` | Manual workflow status transition (UnderReview, PendingInformation, Rejected), recorded in the claim history | `200` result, `400` invalid request or a status set by another workflow, `404` not found, `409` disallowed transition or concurrency conflict |
| PUT | `/api/v1/claims/{claimId}/financial-assessment` | Replace estimated liability and repairer estimate (UnderReview, PendingInformation) | `200` assessment, `400`, `404`, `409` status not assessable, liability below approved amount, or concurrency conflict |
| POST | `/api/v1/claims/{claimId}/approval` | Approve an amount; the status becomes Approved or PartiallyApproved | `200` approval, `400`, `404`, `409` not UnderReview, not assessed, amount above liability or claimed amount, or concurrency conflict |
| POST | `/api/v1/claims/{claimId}/payments` | Record a payment; completed payments drive PartiallySettled / Settled. Optional `Idempotency-Key` header for safe retries | `201` payment and settlement (also for a replayed retry), `400`, `404`, `409` claim not payable, payment limit exceeded, idempotency key reused, or concurrency conflict |
| POST | `/api/v1/claims/{claimId}/payments/{paymentId}/status` | Move a Pending payment to Completed or Failed; a completion updates the settlement | `200` payment and settlement, `400` (including a request for Pending), `404` claim or payment not found, `409` payment already final, claim not payable, payment limit exceeded, or concurrency conflict |
| GET | `/api/v1/claims/{claimId}/payments` | Payments newest first, with approved, settled and remaining amounts | `200`, `400` invalid ID, `404` not found |
| GET | `/api/v1/claims/{claimId}/history` | Audit history newest first | `200`, `400` invalid ID, `404` not found |
| POST | `/api/v1/claims/{claimId}/documents` | Upload one PDF, JPG or PNG (at most 10 MB) as `multipart/form-data`, field `file` | `201` document metadata, `400` missing, empty, too large, wrong type or content, `404` claim not found |
| GET | `/api/v1/claims/{claimId}/documents` | The claim's documents, newest first (metadata only) | `200`, `400` invalid ID, `404` claim not found |
| GET | `/api/v1/claims/{claimId}/documents/{documentId}/download` | The document's file as an attachment | `200` file, `400` invalid IDs, `404` `DocumentNotFound` (unknown, or another claim's document) or `DocumentFileMissing` |

The endpoints are served by three controllers that share the `api/v1/claims` route prefix: `ClaimsController` (list, status counts, exposure, details, status, assessment, approval, history), `ClaimPaymentsController` (the three payment endpoints) and `ClaimDocumentsController` (the three document endpoints). Swagger groups them under those three names.

**Error responses.** `400` is an RFC 7807 `ValidationProblemDetails` (`application/problem+json`) with `errors` keyed by field. `404` and `409` are RFC 7807 `ProblemDetails` (`application/problem+json`) with a stable `code` extension so the client can react without parsing text:

| `code` | Status | Meaning | Client action |
|---|---|---|---|
| `ClaimNotFound` | 404 | No claim has this ID | — |
| `InvalidStatusTransition` | 409 | Not in the lifecycle, or the current status is terminal | Show the message; `detail` lists the allowed next statuses |
| `ConcurrencyConflict` | 409 | The claim changed since the client read it | Reload the claim and retry |
| `AssessmentNotAllowed` | 409 | The claim is not UnderReview or PendingInformation, or the new liability is below the approved amount | Show the message |
| `FinancialAssessmentRequired` | 409 | Approval without an estimated liability above zero | Record the assessment first |
| `ApprovalAmountExceedsLimit` | 409 | The approved amount is above the estimated liability or the claimed amount | Lower the amount, or reassess |
| `PaymentNotAllowed` | 409 | The claim is not approved yet, is Rejected, or is already Settled | Show the message |
| `PaymentLimitExceeded` | 409 | A payment of any status is above the approved amount, or a completed payment would take completed payments above it | `detail` gives the limit (and, for the completed total, the amount still payable) |
| `IdempotencyKeyReused` | 409 | The `Idempotency-Key` already recorded a payment for this claim with a different amount, payment status or reference | Use a new key for a new payment |
| `PaymentNotFound` | 404 | The claim has no payment with this ID (it does not exist or belongs to another claim) | — |
| `InvalidPaymentStatusTransition` | 409 | The payment is already Completed or Failed | Reload the payments |
| `DocumentNotFound` | 404 | The claim has no document with this ID (it does not exist or belongs to another claim) | — |
| `DocumentFileMissing` | 404 | The document's metadata exists but its file is not in document storage (for example the demo-data documents) | — |

The approval also returns `InvalidStatusTransition` when the claim is not UnderReview.

Amount rules that depend on the stored claim (approval limits, payment limit) are `409`, like the other state conflicts; rules about the request alone (negative, zero, more than two decimals, above the `DECIMAL(18,2)` range) are `400` field errors.

```json
{
  "title": "Status transition not allowed.",
  "status": 409,
  "detail": "A claim cannot move from Submitted to Settled. Allowed next statuses: UnderReview.",
  "traceId": "00-…",
  "code": "InvalidStatusTransition"
}
```

`/health` example body:

```json
{ "status": "Healthy", "checks": [ { "name": "database", "status": "Healthy", "description": "Database connection succeeded." } ] }
```

When the check fails, the description is the fixed text `Database connection failed.`. The exception is not included in the response.

### Error handling

Errors are handled in two layers, and every error response is `application/problem+json` with a `traceId` (the request's `HttpContext.TraceIdentifier`, also in the logs).

1. **Expected outcomes are values, not exceptions.** Validation, not found and business conflicts are returned by the services as `ServiceResult` (Invalid / NotFound / Conflict) and mapped by the controller to `400` / `404` / `409` with the codes above. Nothing is written when one is returned: the transaction is rolled back.
2. **Everything else is an exception, handled once.** `GlobalExceptionHandler` (an ASP.NET Core `IExceptionHandler`, registered by `AddApiErrorHandling` / `UseApiErrorHandling`, first in the pipeline) catches any unhandled exception. By then the unit of work has already rolled back any open transaction, so nothing was partially saved. It logs the exception (with stack trace) and returns a `ProblemDetails` without the exception message, SQL text or stack trace, in every environment:

| `code` | Status | When | Client action |
|---|---|---|---|
| `TransientDatabaseError` | 503, `Retry-After: 1` | Deadlock victim (1205), lock timeout (1222) or command timeout (-2) | Retry; retry a payment with the same `Idempotency-Key` |
| `DatabaseUnavailable` | 503, `Retry-After: 30` | Cannot connect, open the database or log in (for example 4060, 18456, network errors) | Try again later |
| `DuplicateRecord` | 409 | A unique or primary key was violated (2627, 2601), for example by a concurrent request that bypassed the normal checks | Reload and check before retrying |
| `UnexpectedError` | 500 | Anything else, including a broken invariant (`ClaimStatusInvariant`) | Report it with the `traceId` |

SQL Server error numbers are classified in Infrastructure (`DatabaseError.Classify`, which also searches inner exceptions), so the API layer does not depend on them. Logging: `500` at Error and `503`/`409` at Warning, each with the exception and stack trace, the method, path, status and `code`; a client-aborted request at Information. The handler runs before ASP.NET Core's developer exception page, so Development returns the same body as Production (tested in both environments). The `400`, `404` and `409` contracts are unchanged: they are produced by the controller from service results and never reach the handler. A request cancelled by the client is logged at Information and answered with `499` (no body). `UseStatusCodePages` also gives an empty `404` (unknown route) or `405` a problem-details body. Transient errors are **not** retried automatically by the server: a retry inside the server would re-run business checks the client has not seen, so the decision is left to the client, which can retry payments safely with an idempotency key.

### `GET /api/v1/claims`

All query parameters are optional and filters are combined with AND.

| Parameter | Type | Default | Rule |
|---|---|---|---|
| `adjusterId` | GUID | none | Must not be the empty GUID. **Development filter only, not authorization** (see below). |
| `claimStatus` | `ClaimStatus` name (`UnderReview`) or number (`2`) | none | Must be a defined status (1–8). |
| `incidentDateFrom` | date `yyyy-MM-dd` | none | Inclusive. |
| `incidentDateTo` | date `yyyy-MM-dd` | none | Inclusive. Must be on or after `incidentDateFrom` when both are given. |
| `claimNumber` | string | none | Trimmed; blank means no search. At most 50 characters after trimming. Matches anywhere in the claim number. `%`, `_`, `[` and `\` are matched literally, not as wildcards. Case sensitivity follows the database collation. |
| `pageNumber` | int | `1` | 1 or greater. A page past the end returns no items but still reports the totals. |
| `pageSize` | int | `10` | 1 to 100. |

Sort order is fixed: `CreatedOn` descending, then `ClaimNumber` descending as a tie-breaker. It is not configurable.

**`adjusterId` is not a security boundary.** Authentication and authorization are out of scope for the MVP, so the client supplies `adjusterId` and any caller can list any adjuster's claims, or all claims by omitting it. It exists so the frontend can show "my caseload" during development. When authentication is added, the adjuster must come from the authenticated identity instead.

`200` response:

```json
{
  "items": [
    {
      "claimId": "…", "claimNumber": "CLM-0001", "status": 2, "claimedAmount": 2500.75,
      "policyId": "…", "incidentDate": "2026-11-03", "createdOn": "2026-12-01T09:00:00Z",
      "adjusterId": "…", "claimedBy": "…", "estimatedLiability": 2000.00, "approvedAmount": null,
      "adjusterName": "Priya Raman", "claimantName": "Oliver Bennett",
      "policyNumber": "UK-MOT-2026-0001", "currencyCode": "GBP"
    }
  ],
  "pageNumber": 1, "pageSize": 10, "totalCount": 11, "totalPages": 2
}
```

`status` is serialized as the numeric `ClaimStatus` value (ASP.NET Core's default enum serialization). `totalPages` is `0` when nothing matches. `adjusterName`, `claimantName`, `policyNumber` and `currencyCode` (the policy's ISO 4217 currency, in which every amount on the claim is expressed) were added for the caseload screen; they are additive and the earlier fields are unchanged.

`400` response: an RFC 7807 `ValidationProblemDetails` (`application/problem+json`) whose `errors` are keyed by parameter name, for example `{ "errors": { "PageSize": ["PageSize must be between 1 and 100."] } }`. Values that cannot be parsed at all (for example `pageNumber=abc` or `claimStatus=NotAStatus`) are rejected by ASP.NET Core model binding with the same response shape before the service runs.

How it works: `ClaimsController` only binds the query and translates the service result into `200` or `400`. `ClaimService` validates the query with `ClaimListQueryValidator`, normalises it into `ClaimListCriteria` (the repository never sees the HTTP query DTO) and calls `IClaimRepository.SearchAsync`. The repository runs two parameterized Dapper queries from `ClaimQueries`, `CountClaims` and `SearchClaims`. Both share one `WHERE` fragment in which a `NULL` parameter disables its filter, and both use `OPTION (RECOMPILE)` so each call gets a plan for the filters actually supplied. Parameters are built with `DynamicParameters` and explicit types: `Status` as `SMALLINT`, dates as `DATE`, `Offset` as `BIGINT`. The offset is computed as `((long)pageNumber - 1) * pageSize`, so `pageNumber=2147483647` cannot overflow. The claim-number search is escaped (`\` first, then `%`, `_`, `[`) and matched with `LIKE … ESCAPE '\'`. The page query is skipped when the count is zero. `SearchClaims` selects the page from `dbo.Claim` alone (same filter and order as the count) in a derived table and only then joins those rows to `dbo.[User]` (adjuster and claimant) and `dbo.Policy` for the display columns; the foreign keys are `NOT NULL`, so the joins are inner. The request's `CancellationToken` is passed through the controller, service, repository and Dapper.

### `GET /api/v1/claims/status-counts`

Counts the claims in each status that match the same filters as the list. Parameters: `adjusterId`, `incidentDateFrom`, `incidentDateTo` and `claimNumber`, with the list's rules (validated by the same `ClaimListQueryValidator` filter rules, so the same `400` responses). There is no status filter, because the counts are broken down by status, and no paging; a `claimStatus` parameter is ignored.

`200` response (from the demo data):

```json
{
  "totalCount": 12,
  "counts": [
    { "status": 1, "count": 2 }, { "status": 2, "count": 3 }, { "status": 3, "count": 1 },
    { "status": 4, "count": 2 }, { "status": 5, "count": 1 }, { "status": 6, "count": 1 },
    { "status": 7, "count": 1 }, { "status": 8, "count": 1 }
  ]
}
```

Every defined status is returned, in enum order, with `0` when none match, so the client never has to interpret a missing entry. `totalCount` equals the list's `totalCount` for the same filters.

How it works: `ClaimService.GetStatusCountsAsync` validates the query, builds `ClaimListCriteria` without a status (the claim-number search is trimmed exactly as for the list) and calls `IClaimRepository.CountByStatusAsync`. That runs one parameterized query, `ClaimQueries.CountClaimsByStatus` (`SELECT Status, COUNT(*) … GROUP BY Status OPTION (RECOMPILE)`), using the same shared `WHERE` fragment and typed parameters as the list, with `@Status` always `NULL`. The service zero-fills the statuses the query did not return. The route is a literal segment, so ASP.NET Core matches it before `{claimId}`.

### `GET /api/v1/claims/exposure-summary`

Outstanding liability exposure of the open claims that match the filters, grouped by policy currency. Parameters are exactly those of `status-counts` (`adjusterId`, `incidentDateFrom`, `incidentDateTo`, `claimNumber`, validated by the same rules, so the same `400` responses); a `claimStatus` parameter is ignored.

For each currency (from `Policy.CurrencyCode`):

| Field | Meaning |
|---|---|
| `openClaimCount` | Claims in every status except Settled and Rejected |
| `totalEstimatedLiability` | Sum of `EstimatedLiability` of those open claims |
| `approvedUnpaidAmount` | `ApprovedAmount` minus Completed payments, summed over the Approved, PartiallyApproved and PartiallySettled claims. Pending and Failed payments do not reduce it; other open statuses contribute 0 even if an approved amount is stored |

`200` response (from the demo data, no filters):

```json
{
  "currencies": [
    { "currencyCode": "AUD", "openClaimCount": 2, "totalEstimatedLiability": 23000.00, "approvedUnpaidAmount": 3000.00 },
    { "currencyCode": "EUR", "openClaimCount": 1, "totalEstimatedLiability": 7000.00, "approvedUnpaidAmount": 0.00 },
    { "currencyCode": "GBP", "openClaimCount": 2, "totalEstimatedLiability": 9200.00, "approvedUnpaidAmount": 5400.00 },
    { "currencyCode": "INR", "openClaimCount": 1, "totalEstimatedLiability": 160000.00, "approvedUnpaidAmount": 0.00 },
    { "currencyCode": "SGD", "openClaimCount": 2, "totalEstimatedLiability": 14900.00, "approvedUnpaidAmount": 0.00 },
    { "currencyCode": "USD", "openClaimCount": 2, "totalEstimatedLiability": 62000.00, "approvedUnpaidAmount": 20000.00 }
  ]
}
```

Only currencies with at least one open claim are returned, ordered by currency code; with no open claims the list is empty. Amounts in different currencies are never added together.

How it works: `ClaimService.GetExposureSummaryAsync` validates the query with the same validator as the status counts, builds the same `ClaimListCriteria` (no status, trimmed claim-number search) and calls `IClaimRepository.GetExposureByCurrencyAsync`. That runs one parameterized query, `ClaimQueries.ExposureByCurrency`: the open claims are filtered from `dbo.Claim` with the shared `WHERE` fragment (`@Status` `NULL`), joined to `dbo.Policy` for the currency, completed payments are summed per claim with `OUTER APPLY` (covered by `IX_ClaimPayment_ClaimId`, which includes `PaymentStatus` and `Amount`), and the result is grouped by currency. The status and payment-status values are sent as typed parameters from the enums, not written into the SQL. The route is a literal segment, matched before `{claimId}`.

### `GET /api/v1/claims/{claimId}`

`claimId` must be a GUID. A malformed value (`/claims/abc`) is rejected by model binding and the empty GUID by the service; both return `400` with the error keyed `claimId`. The route deliberately has no `:guid` constraint, which would have turned a malformed ID into a `404`.

`200` response (abridged values):

```json
{
  "claimId": "6f1c…", "claimNumber": "CLM-0001", "status": 7,
  "claimedAmount": 1200.00, "estimatedLiability": 1000.00, "approvedAmount": 900.00, "repairerEstimateAmount": 950.00,
  "incidentDate": "2026-11-03", "description": "Rear-end collision at junction.",
  "createdOn": "2026-12-01T09:00:00Z", "updatedOn": "2026-12-05T10:12:00Z",
  "rowVersion": "AAAAAAAAB9E=",
  "claimant": { "userId": "…", "name": "Priya Claimant", "email": "priya@example.test" },
  "adjuster": { "userId": "…", "name": "Alex Adjuster", "email": "alex@example.test" },
  "policy": { "policyId": "…", "policyNumber": "POL-1001", "policyName": "Motor Comprehensive",
              "coverageAmount": 25000.00, "currencyCode": "GBP", "policyStatus": 1 },
  "paymentSummary": {
    "settledAmount": 400.00, "remainingAmount": 500.00,
    "payments": [
      { "paymentId": "…", "amount": 400.00, "paymentStatus": 2, "paymentDate": "2026-12-05T00:00:00Z", "paymentReference": "PAY-1" },
      { "paymentId": "…", "amount": 100.00, "paymentStatus": 1, "paymentDate": null, "paymentReference": "PAY-2" }
    ]
  },
  "documents": [
    { "documentId": "…", "fileName": "estimate.pdf", "contentType": "application/pdf", "fileSize": 1024,
      "uploadedBy": "…", "uploadedOn": "2026-12-02T08:00:00Z" }
  ],
  "history": [
    { "claimHistoryId": "…", "fieldName": 1, "oldValue": "UnderReview", "newValue": "PartiallyApproved",
      "reason": null, "actionTakenBy": "…", "actionTakenOn": "2026-12-04T15:30:00Z" }
  ]
}
```

- `settledAmount` is the sum of **completed** payments only; `remainingAmount` is `approvedAmount - settledAmount`, or `null` when nothing has been approved. `payments` lists every payment, whatever its status, oldest first.
- `history` is **newest first**. Status entries store the status **names** in `oldValue`/`newValue`.
- `documents` expose metadata only; the server-side file name and storage path are never returned.
- `rowVersion` is the concurrency token (base64) to send back with a status change.
- `claimant`, `adjuster` and `policy` are `null` if the related record cannot be found, instead of failing the whole response. (The foreign keys make this unreachable today; it is defensive.)
- Enums (`status`, `policyStatus`, `paymentStatus`, `fieldName`) are numbers, as on the list endpoint.

How it works: `ClaimDetailsService` reads the claim through `IUnitOfWork`, then runs a fixed set of single-key queries through the existing repositories: claimant and adjuster (`User` by ID), policy, payments, documents and history, each filtered by the claim's own keys. That is seven queries per request whatever the number of payments, documents or history rows, so there is no N+1. They run one after another on the request's single connection, inside one **SNAPSHOT** transaction.

**Consistency.** Without a transaction, each query saw a different moment: a payment completed between the claim query and the payment query produced a response whose payments included the completion while the claim status did not. The options considered:

| Option | Consistent across the 7 queries? | Cost |
|---|---|---|
| READ COMMITTED, separate queries (before) | No | None |
| One `QueryMultiple` batch under READ COMMITTED | No (fewer round trips only) | None |
| `READ_COMMITTED_SNAPSHOT` database option | No (per statement only) | Changes every reader's semantics |
| REPEATABLE READ / SERIALIZABLE transaction | Yes | Shared (and range) locks held for the whole read: payment and claim writers wait, and deadlocks with the payment `UPDLOCK` become possible |
| Compare the claim `rowVersion` before and after, retry | Yes, only while every child write also updates the claim row | Retry code; breaks silently for a future writer that does not |
| **SNAPSHOT transaction (chosen)** | **Yes**: every query sees the committed data as of the first read | No shared locks (readers and writers never block each other); SQL Server keeps row versions in tempdb for every write; needs `ALLOW_SNAPSHOT_ISOLATION ON` (script 010) |

The response can be slightly older than the moment it arrives (like any read); the returned `rowVersion` identifies exactly which version of the claim it describes, and a later write with it gets `409` if anything changed. Only this read uses SNAPSHOT: every write keeps READ COMMITTED with its explicit locks, so the payment locking strategy is unchanged. `GET …/payments` and `GET …/history` are not changed: the payment list combines the claim's approved amount, which cannot change once payments exist, with the payments, and the history list reads only the history.

### `POST /api/v1/claims/{claimId}/status`

Moves a claim through the manual review workflow. `newStatus` must be UnderReview, PendingInformation or Rejected; approval statuses are set only by `POST …/approval` and settlement statuses only by `POST …/payments`. There is no field that sets the status directly, and the server decides whether the move is allowed.

Headers: `Content-Type: application/json`. The acting adjuster comes from `IUserContext` (see below); in Development an optional `X-Adjuster-Id: <user ID>` header overrides it.

```json
{
  "newStatus": 3,
  "reason": "Awaiting additional repair documentation",
  "rowVersion": "AAAAAAAAB9E="
}
```

| Field | Rule |
|---|---|
| `newStatus` | Required. A `ClaimStatus` number: 2 (UnderReview), 3 (PendingInformation) or 6 (Rejected). A name, an undefined number, or any other status (Submitted, Approved, PartiallyApproved, PartiallySettled, Settled) is a `400`; the message names the endpoint that sets it. |
| `reason` | Optional, at most 500 characters after trimming; blank is stored as `null`. Saved on the history entry. |
| `rowVersion` | Required. The claim's `rowVersion` from the details response, unchanged (8 bytes, base64). |

`200` response:

```json
{ "claimId": "6f1c…", "previousStatus": 2, "status": 3, "updatedOn": "2026-12-13T10:00:00Z", "rowVersion": "AAAAAAAAB9I=" }
```

Checks, in order (the first failure is returned):

1. Request shape and acting user present, and `newStatus` is a manual workflow status → `400` (`ClaimId`, `NewStatus`, `RowVersion`, `Reason`, `ActingUserId`).
2. The acting user exists and is an **Adjuster** → otherwise `400` keyed `ActingUserId`. Any adjuster may change any claim, not only the assigned one.
3. Inside a transaction: the claim exists → otherwise `404`.
4. The supplied `rowVersion` matches → otherwise `409 ConcurrencyConflict` (checked before the lifecycle, because a stale client chose the new status from a state that no longer exists).
5. The transition is in the lifecycle → otherwise `409 InvalidStatusTransition`.
6. `UPDATE … WHERE RowVersion = @RowVersion`. Zero rows means someone changed the claim between the read and the write → `409 ConcurrencyConflict`.
7. Insert the `ClaimHistory` entry (`FieldName = Status`, old and new status names, reason, acting adjuster) and commit.

Any `404`/`409` rolls the transaction back. An exception (for example a SQL error on the history insert) rolls back the claim update and returns `500`; nothing is partially saved.

**The current user is a development stand-in, not authentication.** Authentication is out of scope for the MVP. The Application layer asks `IUserContext` for the current user's ID; the API's `DevelopmentUserContext` (scoped, one per request) returns the `DevelopmentUser:UserId` value from configuration, so every request acts as that one "logged-in" adjuster and Swagger UI works without extra input. In the Development environment only, an `X-Adjuster-Id` header overrides it, so a demo can act as a second adjuster; outside Development the header is ignored. The user is checked against `dbo.[User]` and must be an adjuster. When authentication is added, only `DevelopmentUserContext` is replaced (by one that reads the authenticated principal). It is deliberately not a static class: a static value would be shared across concurrent requests.

### `PUT /api/v1/claims/{claimId}/financial-assessment`

Replaces the adjuster's assessment of the claim. A `PUT` replaces the whole assessment: an omitted or `null` `repairerEstimateAmount` clears the stored estimate.

```json
{ "estimatedLiability": 120000, "repairerEstimateAmount": 115000, "rowVersion": "AAAAAAAAB9E=" }
```

| Field | Rule |
|---|---|
| `estimatedLiability` | Required, ≥ 0, at most two decimal places. |
| `repairerEstimateAmount` | Optional, ≥ 0, at most two decimal places. |
| `rowVersion` | Required, from the claim. |

Allowed while the claim is **UnderReview** or **PendingInformation** (the review states). A Submitted claim must first be taken into review; once approved, the liability is fixed, because Approved and PartiallyApproved are defined by comparing it with the approved amount. Otherwise `409 AssessmentNotAllowed`. The liability may not drop below an approved amount already on the claim (`409 AssessmentNotAllowed`).

Each changed amount gets its own history entry (`EstimatedLiability`, `RepairerEstimateAmount`; values like `"120000.00"`), written in the same transaction as the update. Re-sending the current values changes and records nothing, and returns the unchanged `rowVersion`.

`200` response:

```json
{ "claimId": "6f1c…", "status": 2, "claimedAmount": 125000.00, "estimatedLiability": 120000, "repairerEstimateAmount": 115000,
  "approvedAmount": null, "updatedOn": "2026-12-13T10:00:00Z", "rowVersion": "AAAAAAAAB9I=" }
```

### `POST /api/v1/claims/{claimId}/approval`

```json
{ "approvedAmount": 100000, "reason": "Approved based on assessment", "rowVersion": "AAAAAAAAB9I=" }
```

Checks, in order: request shape (`approvedAmount` required, > 0, two decimals; `reason` ≤ 500) and acting adjuster → `400`; claim exists → `404`; `rowVersion` matches → `409 ConcurrencyConflict`; the claim is **UnderReview** (the only status from which the lifecycle allows Approved and PartiallyApproved) → `409 InvalidStatusTransition`; the claim has been assessed, meaning an estimated liability above zero → `409 FinancialAssessmentRequired`; the amount is not above the estimated liability, then not above the claimed amount → `409 ApprovalAmountExceedsLimit`.

The status is derived, never chosen by the client: **Approved** when the amount equals the estimated liability, **PartiallyApproved** when it is lower. The claim's approved amount and status and two history entries (`ApprovedAmount` and `Status`, both carrying the reason) are written in one transaction.

`200` response:

```json
{ "claimId": "6f1c…", "previousStatus": 2, "status": 5, "approvedAmount": 100000, "estimatedLiability": 120000,
  "claimedAmount": 125000.00, "updatedOn": "2026-12-13T10:05:00Z", "rowVersion": "AAAAAAAAB9M=" }
```

### `POST /api/v1/claims/{claimId}/payments`

```json
{ "amount": 20000, "paymentReference": "PAY-2026-0004", "paymentStatus": 2, "rowVersion": "AAAAAAAAB9M=" }
```

| Field | Rule |
|---|---|
| `amount` | Required, > 0, at most two decimal places. |
| `paymentStatus` | Required. `1` Pending, `2` Completed, `3` Failed. |
| `paymentReference` | Optional, at most 100 characters after trimming. Deliberately **not** unique: references come from external payment systems and may repeat or be missing. Duplicates are prevented by the idempotency key instead. |
| `Idempotency-Key` header | Optional, 1–100 visible ASCII characters (no spaces), compared exactly (case-sensitive). A new GUID per payment is typical. |
| `rowVersion` | Required, from the claim. |

Payments are accepted while the claim is **Approved**, **PartiallyApproved** or **PartiallySettled** and has an approved amount above zero. Earlier statuses (nothing approved yet), **Rejected** and **Settled** give `409 PaymentNotAllowed`. No single payment, whatever its status, may be above the approved amount (`409 PaymentLimitExceeded`): a larger pending payment could never be completed. Only completed payments count towards the total: a completed payment that would take completed payments above the approved amount also gives `409 PaymentLimitExceeded`. Pending and failed payments are stored but not counted, so up to the approved amount they are not limited by what remains. A completed payment gets `PaymentDate` = now (UTC); pending and failed ones have none.

After the payment, the claim moves to **PartiallySettled** (completed payments above zero, below the approved amount) or **Settled** (equal to it); with no completed payments the status is unchanged. A status change gets a history entry whose reason names the payment, for example `Completed payment PAY-2026-0004 of 20000.00; settled 20000.00 of 100000.00.` The claim row is updated on every payment, even without a status change, so its `rowVersion` moves on and other clients holding the old one get `409` and reload the new settled amounts.

`201` response:

```json
{
  "claimId": "6f1c…",
  "payment": { "paymentId": "0b7e…", "amount": 20000, "paymentStatus": 2, "paymentDate": "2026-12-13T10:10:00Z",
               "paymentReference": "PAY-2026-0004", "createdOn": "2026-12-13T10:10:00.1234567" },
  "previousStatus": 5, "status": 7, "approvedAmount": 100000.00, "settledAmount": 20000.00, "remainingAmount": 80000.00,
  "updatedOn": "2026-12-13T10:10:00.1234567", "rowVersion": "AAAAAAAAB9Q=", "replayed": false
}
```

**Transaction and locking.** The steps run in one transaction, and any failure, `404` or `409` rolls back all of them:

1. Read the claim **with an update lock** (`SELECT … FROM dbo.Claim WITH (UPDLOCK, ROWLOCK)`, `IClaimRepository.GetByIdForUpdateAsync`). The lock is held until commit or rollback.
2. Check the row version, the status and the approved amount.
3. Read the completed-payment total (`SUM … WHERE PaymentStatus = Completed`).
4. Check the cumulative limit.
5. Insert the payment.
6. Recalculate the settled and remaining amounts and the settlement status.
7. Update the claim (`WHERE RowVersion = @RowVersion`).
8. Insert the history entry if the status changed, then commit.

Why the lock: the row-version check alone happens before the total is read, so two requests could both read the same total and both pass the limit. Update locks conflict with each other (unlike shared locks), so a second payment request for the same claim waits at step 1 until the first finishes, then reads the claim and total as committed. With the original row version it then gets `409 ConcurrencyConflict`; with a fresh one it is checked against the new total. Payment requests for different claims do not block each other (row lock). Under READ COMMITTED SNAPSHOT the same holds: the update-locked read returns the latest committed row, and the total is read by a later statement, after the lock is granted. This relies on every writer of `ClaimPayment` taking the claim lock first; the two payment endpoints (record, and status change) are the only ones.

**Idempotency (safe retries).** A client that times out cannot tell whether the payment was recorded. Without a key, a blind retry with the same body is already rejected (`409 ConcurrencyConflict`, because the first payment changed the claim's `rowVersion`), but the client does not learn the outcome, and a client that reloads the claim and resends creates a second payment. With an `Idempotency-Key` header:

1. The key is looked up inside the payment transaction, **after** the claim-row lock and **before** the row-version check (a retry carries the row version the original request made stale).
2. Not found: the payment is recorded as usual, and the key, the new `PaymentId` and a JSON snapshot of the `201` response are inserted into `dbo.ClaimPaymentIdempotency` **in the same transaction**, so both are stored or neither is.
3. Found, and the request has the same amount, payment status and (trimmed) reference: the stored response is returned with `201`, `"replayed": true` and header `Idempotent-Replayed: true`. No payment is recorded and nothing is written. The body is the **original** response: its amounts, status and `rowVersion` are those at the time of the first request (reload the claim for its current state).
4. Found with a different payload: `409 IdempotencyKeyReused`; nothing is written.

Only successful requests are stored, so a request that failed (`400`, `404`, `409`, `5xx`) can be retried with the same key. Concurrent requests with the same key are serialized by the claim-row lock: the second waits, then finds the first one's key and replays it. The primary key `(ClaimId, IdempotencyKey)` guarantees at database level that a key records at most one payment per claim, even for a writer that bypassed the lock (it would get `409 DuplicateRecord`). Keys are scoped to the claim: the same key on another claim is a different request.

**Why not a unique payment reference:** references come from external systems; they may legitimately repeat (a provider reusing a batch reference) or be absent (pending payments), so a unique constraint would reject valid payments and still not protect requests without one, and it cannot return the original result to a retrying client.

### `POST /api/v1/claims/{claimId}/payments/{paymentId}/status`

Moves a **Pending** payment to **Completed** or **Failed** (see Payment lifecycle).

```json
{ "paymentStatus": 2, "paymentReference": "BANK-REF-77", "reason": "Bank confirmed transfer", "rowVersion": "AAAAAAAAB9Q=" }
```

| Field | Rule |
|---|---|
| `paymentStatus` | Required: `2` Completed or `3` Failed. `1` Pending (or an undefined number) is a `400`: nothing can return to Pending. |
| `paymentReference` | Optional, at most 100 characters after trimming. When supplied it replaces the stored reference (for example the bank's reference on completion); when omitted the stored one is kept. |
| `reason` | Optional, at most 300 characters (the history entry also names the payment, within the 500-character column). |
| `rowVersion` | Required: the **claim's** row version. Payments are part of the claim, so a change to the claim or any of its payments makes it stale. No row version was added to `ClaimPayment`. |

Checks, in order: request shape (`400`), acting adjuster (`400`), then inside one transaction: lock the claim row (`404 ClaimNotFound`); the payment exists **and belongs to this claim** (`404 PaymentNotFound`); the row version matches (`409 ConcurrencyConflict`); the payment is Pending (`409 InvalidPaymentStatusTransition`); for a completion, the claim is payable with an approved amount (`409 PaymentNotAllowed`) and completed payments plus this amount stay within the approved amount (`409 PaymentLimitExceeded`). Then:

1. Update the payment with `WHERE PaymentId = @PaymentId AND ClaimId = @ClaimId AND PaymentStatus = Pending` (compare-and-set; zero rows is `409`). Completed sets `PaymentDate` to now (UTC).
2. For a completion, recalculate the settled amount and the settlement status (`ClaimStatusInvariant` checks it).
3. Update the claim (`WHERE RowVersion = @RowVersion`), even without a status change, so its row version moves on.
4. Insert a history entry `FieldName = PaymentStatus` (old and new payment status; the reason names the payment, its amount and ID, followed by the request's reason) and, if the claim's status changed, a `Status` entry. Commit.

Concurrency: the claim-row update lock is the same one taken when recording a payment, so completions, failures and new payments for one claim run one at a time and each sees the committed total; the compare-and-set on Pending is a second guard that a final status is never overwritten. Any error rolls back the payment, the claim and the history together.

`200` response:

```json
{
  "claimId": "6f1c…",
  "payment": { "paymentId": "0b7e…", "amount": 500.00, "paymentStatus": 2, "paymentDate": "2026-12-13T11:00:00Z",
               "paymentReference": "BANK-REF-77", "createdOn": "2026-12-13T10:10:00.1234567" },
  "previousPaymentStatus": 1, "previousStatus": 4, "status": 7,
  "approvedAmount": 2000.00, "settledAmount": 500.00, "remainingAmount": 1500.00,
  "updatedOn": "2026-12-13T11:00:00.1234567", "rowVersion": "AAAAAAAAB9U="
}
```

### `GET /api/v1/claims/{claimId}/payments`

`200` response (payments newest first, by when they were recorded):

```json
{ "claimId": "6f1c…", "approvedAmount": 100000.00, "settledAmount": 20000.00, "remainingAmount": 80000.00,
  "payments": [ { "paymentId": "0b7e…", "amount": 20000.00, "paymentStatus": 2, "paymentDate": "…", "paymentReference": "PAY-2026-0004", "createdOn": "…" } ] }
```

`approvedAmount` and `remainingAmount` are `null` before approval. Unknown claim → `404 ClaimNotFound`.

### `GET /api/v1/claims/{claimId}/history`

`200` response: an array, newest first.

```json
[ { "claimHistoryId": "…", "fieldName": 1, "oldValue": "PartiallyApproved", "newValue": "PartiallySettled",
    "reason": "Completed payment PAY-2026-0004 of 20000.00; settled 20000.00 of 100000.00.",
    "actionTakenBy": "ad000000-…", "actionTakenOn": "2026-12-13T10:10:00.1234567" } ]
```

`fieldName`: `1` Status, `2` AdjusterId, `3` EstimatedLiability, `4` ApprovedAmount, `5` RepairerEstimateAmount, `6` Description. Unknown claim → `404 ClaimNotFound`. The same entries appear in the claim details response.

**Payment item change:** payment items (here and in the claim details) now also carry `createdOn`. This is an added field; nothing was removed or renamed.

### `POST /api/v1/claims/{claimId}/documents`

`multipart/form-data` with the file in the `file` field:

```http
POST /api/v1/claims/{claimId}/documents
Content-Type: multipart/form-data; boundary=----b

------b
Content-Disposition: form-data; name="file"; filename="repair estimate.pdf"
Content-Type: application/pdf

%PDF-1.7 …
------b--
```

`201 Created` (with `Location: /api/v1/claims/{claimId}/documents/{documentId}/download`):

```json
{ "documentId": "5d2e…", "fileName": "repair estimate.pdf", "contentType": "application/pdf", "fileSize": 154214,
  "uploadedBy": "ad000000-0000-0000-0000-000000000001", "uploadedOn": "2026-12-13T12:29:41.4466667" }
```

Checks, in order (`UploadDocumentRequestValidator`, then `ClaimDocumentService`):
1. Claim ID not empty; acting user present (`400`).
2. A file was sent, it is not empty, it is at most 10 MB (10,485,760 bytes), its name is at most 255 characters, its extension is `.pdf`, `.jpg`, `.jpeg` or `.png`, and its declared MIME type is that extension's type (`application/pdf`, `image/jpeg`, `image/png`). Failures are `400` with `errors.file`.
3. The acting user is an adjuster (`400 ActingUserId`).
4. The claim exists (`404 ClaimNotFound`).
5. The file's first bytes match its type's signature (`%PDF-`; `FF D8 FF`; the 8-byte PNG signature), so a renamed HTML or executable file is refused (`400`, `errors.file`).
6. The file is written to storage, then the `Document` row is inserted.

The request body is limited to 11 MB (10 MB plus 1 MB for the multipart framing) by `[RequestSizeLimit]` and `[RequestFormLimits]`; a larger body is refused by the server before the service runs. `fileName` is the last segment of the uploaded name with control characters removed; it is metadata only. The stored `contentType` is the canonical type for the extension, not whatever the client sent.

### `GET /api/v1/claims/{claimId}/documents`

`200`: an array of the items above, newest first. Unknown claim → `404 ClaimNotFound`.

### `GET /api/v1/claims/{claimId}/documents/{documentId}/download`

`200` with the file, `Content-Type` set to the stored type, `Content-Disposition: attachment; filename=…; filename*=UTF-8''…` (the original name) and `X-Content-Type-Options: nosniff`. The document must belong to the claim in the route: another claim's document returns `404 DocumentNotFound`, exactly like an unknown ID. Metadata without a file (the demo-data documents) returns `404 DocumentFileMissing`.

**Storage and consistency.**
- `IDocumentStorage` (Application) has one implementation, `LocalDocumentStorage` (Infrastructure). Files live under `DocumentStorage:RootPath`, in a folder per claim: `{claimId:N}/{guid:N}{extension}`. That relative key is stored in `Document.StoragePath`; the server-generated name in `StoredFileName`. The uploader's file name is never used in a path, and neither the key nor the root is returned by the API.
- Files are created with `FileMode.CreateNew`, so an existing file is never overwritten; a write that fails part-way deletes its partial file.
- Every key is resolved against the root and refused if it is rooted or resolves outside it, so a stored path cannot point elsewhere on the disk. No endpoint accepts a path.
- If writing the file fails, no row is inserted. If inserting the row fails after the file was written, the service deletes the file and rethrows (the error handler then returns its usual `500`/`503`).
- Repositories do no file I/O; the service orchestrates storage and the repository.

### API conventions

- REST over JSON, versioned at `/api/v1`.
- Not built yet: repairer communication resources.
- Status changes are a **transition command**, not a `PATCH` of a status field; the server validates legality.
- DTOs only; database entities are never exposed directly.
- Status codes: `400` invalid request, `404` not found, `409` business rule or state conflict, `500` unexpected error.
- Application services return `ServiceResult<T>`: a value, validation errors keyed by field, or a `ServiceError` (code, title, detail) for not found or conflict. They do not throw for expected outcomes. The claim controllers map them to `200`/`400`/`404`/`409` through one shared method, `ClaimsControllerBase.ToErrorResult`.
- OpenAPI document served by Swagger UI at `/swagger` in Development.

## Database Design

The full schema (an ER diagram and, for every table, its columns, types, constraints, indexes and enum values) is in [docs/database-schema.md](docs/database-schema.md). The summary below explains the design choices.

Seven tables in the `dbo` schema, created by the scripts in `database/` in this order (each depends only on earlier ones). `007_Add_ClaimHistory_Reason.sql` adds a column, `008_Create_ClaimPaymentIdempotency.sql` adds the idempotency table, and `009_Add_ClaimHistory_PaymentStatus.sql` widens the history field range, and `010_Enable_Snapshot_Isolation.sql` sets `ALLOW_SNAPSHOT_ISOLATION ON` (a database option, not a table) for the claim details read. Demo data is provided separately by `database/setup/ProtectYou_Setup.sql` (see Create the database).

| # | Table | Key columns and relationships | Constraints and indexes |
|---|---|---|---|
| 1 | `[User]` | `UserId` PK; `Email` unique; `UserType` (1 Claimant, 2 Adjuster, 3 PartnerRepairer) | `CK_User_UserType` |
| 2 | `Policy` | `PolicyId` PK; `PolicyNumber` unique; `UserId` → `User`; `StartDate`/`EndDate` (`DATE`); `CoverageAmount`; `CurrencyCode CHAR(3)`; `PolicyStatus` (1 Active, 2 Expired, 3 Cancelled) | `CoverageAmount >= 0`, `EndDate >= StartDate`, status range; `IX_Policy_UserId` |
| 3 | `Claim` | `ClaimId` PK; `ClaimNumber` unique; `ClaimedBy`, `AdjusterId` → `User`; `PolicyId` → `Policy`; `Status` (1–8, see Claim lifecycle); amounts; `IncidentDate DATE`; `CreatedOn`/`UpdatedOn`; `RowVersion ROWVERSION` | `ClaimedAmount > 0`, `EstimatedLiability >= 0`, `ApprovedAmount`/`RepairerEstimateAmount >= 0` when present, `ApprovedAmount <= EstimatedLiability`, `ApprovedAmount <= ClaimedAmount`, status range; indexes on `PolicyId`, `ClaimedBy`, `AdjusterId`, `Status` |
| 4 | `ClaimHistory` | `ClaimHistoryId` PK; `ClaimId` → `Claim`; `ActionTakenBy` → `User` (nullable); `FieldName` (1 Status, 2 AdjusterId, 3 EstimatedLiability, 4 ApprovedAmount, 5 RepairerEstimateAmount, 6 Description, 7 PaymentStatus (script 009)); `OldValue`/`NewValue`; `Reason NVARCHAR(500) NULL` (added by script 007); `ActionTakenOn` defaults to `SYSUTCDATETIME()` | Field range; `IX_ClaimHistory_ClaimId_ActionTakenOn` |
| 5 | `ClaimPayment` | `PaymentId` PK; `ClaimId` → `Claim`; `Amount`; `PaymentStatus` (1 Pending, 2 Completed, 3 Failed); `PaymentDate`; `PaymentReference`; `CreatedOn` defaults to `SYSUTCDATETIME()` | `Amount > 0`, status range; `IX_ClaimPayment_ClaimId` including `PaymentStatus` and `Amount` (covers the completed-amount sum) |
| 6 | `Document` | `DocumentId` PK; `ClaimId` → `Claim`; `UploadedBy` → `User`; file name, stored name, content type, `FileSize BIGINT`, storage path; `UploadedOn` defaults to `SYSUTCDATETIME()` | `FileSize >= 0`; `IX_Document_ClaimId` |
| 7 | `ClaimPaymentIdempotency` (script 008) | PK `(ClaimId, IdempotencyKey)`; `ClaimId` → `Claim`; `PaymentId` → `ClaimPayment`, unique; `IdempotencyKey NVARCHAR(100)` with binary collation (case-sensitive); `ResponseJson NVARCHAR(MAX)` (the original response); `CreatedOn` defaults to `SYSUTCDATETIME()` | One payment per key and claim; one key per payment |

Conventions: `UNIQUEIDENTIFIER` keys, `DECIMAL(18,2)` money, `SMALLINT` enums, `DATETIME2` timestamps (UTC), `DATE` date-only values, `NVARCHAR` text. All constraints are explicitly named. Foreign keys use the default `NO ACTION` (no cascades). Every script can be re-run safely: each table and index is created only if missing, and each added column only if absent. Schema changes after the initial six scripts are new, additive scripts (007 onwards) rather than edits to earlier ones, so a database created from the earlier scripts is upgraded by running the new ones.

**Why `Reason` is a column:** the status-change request carries a reason. Dropping it would lose the "why" from the audit trail, and folding it into `NewValue` would mix data with commentary. A nullable `NVARCHAR(500)` column (matching the request limit) keeps it queryable and lets future history entries (for example amount changes) record a reason too.

Not enforced by the database (belongs to Application services, inside a transaction): claim status transitions and the amount requirements for approval and settlement statuses (both now enforced by `ClaimStatusService`), and the cumulative rule that completed payments must not exceed `ApprovedAmount` (enforced by the payment services under the claim-row lock, because it spans rows).

Indexes are deliberately not added on `User.UserType` (small table, low selectivity) or on `ClaimHistory.ActionTakenBy` and `Document.UploadedBy` (no query filters by them, and users are never deleted).

Not implemented (out of this task's scope): repairer communication, market reference data, and a separate repairer organisation table.

## Setup Instructions

### Prerequisites

- Windows with SQL Server or LocalDB, **or** macOS / Linux with Docker (see [macOS and Linux: SQL Server in Docker](#macos-and-linux-sql-server-in-docker))
- .NET SDK capable of targeting .NET 8 (verified with SDK 9.0.301)
- SQL Server: on Windows, a default instance on `localhost` (used by both `appsettings` files) or LocalDB (`MSSQLLocalDB`) with a connection-string override, both with Windows authentication; on any platform, the Docker container below with a SQL login. The `ProtectYou` database is created by the setup script below.
- `sqlcmd` (or SSMS / Azure Data Studio) to run the schema scripts.
- Node.js 18.19+, 20.11+ or 22 (verified with Node 22.12.0 and npm 11.0.0). No global Angular CLI is needed: the project uses its own Angular 19 CLI through `npm` and `npx` (a newer global `ng` is ignored inside the project).
- Chrome, for the frontend unit tests (Karma runs it headless).

### Database connection

The API reads `ConnectionStrings:DefaultConnection`:

| Source | Value |
|---|---|
| `src/ProtectYou.API/appsettings.json` | `Server=localhost;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;` |
| `src/ProtectYou.API/appsettings.Development.json` (overrides in Development) | `Server=localhost;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;` |
| Environment variable (overrides both) | `ConnectionStrings__DefaultConnection`, for example `Server=(localdb)\MSSQLLocalDB;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;` to use LocalDB |

The database must exist on the instance the connection string names: SSMS connected to `localhost` and the API connected to LocalDB are two separate instances, and a missing database is reported as `Cannot open database "ProtectYou" requested by the login. The login failed.`

**Document storage.** Uploaded files are written under `DocumentStorage:RootPath` (`appsettings.json`, or the `DocumentStorage__RootPath` environment variable). When it is empty, as committed, files go to a `ProtectYou/Documents` folder under the user's local application-data folder (`Environment.SpecialFolder.LocalApplicationData` in .NET 8), outside the repository and outside anything the API serves:

| OS | Default folder |
|---|---|
| Windows | `%LOCALAPPDATA%\ProtectYou\Documents` |
| macOS | `~/Library/Application Support/ProtectYou/Documents` (.NET 8 changed this folder on macOS; earlier versions used `~/.local/share`) |
| Linux | `$XDG_DATA_HOME/ProtectYou/Documents`, by default `~/.local/share/ProtectYou/Documents` |

 A relative path is resolved against the API's output folder. The API process needs write access to the folder; it is created on the first upload. The automated tests always use a temporary directory and delete it afterwards.

Both committed values use Windows authentication and contain no credentials. Any connection string that needs a password must go in an environment variable or user secrets, never in `appsettings*.json`. The API fails at startup with a clear message if the setting is missing.

### Create the database (one file, with demo data)

The quickest way for anyone to get a working database is the single setup script. It creates the `ProtectYou` database if it does not exist, creates every table (the same schema as `database/001`–`010`) and loads demo data:

```powershell
sqlcmd -S localhost -E -C -b -i database\setup\ProtectYou_Setup.sql
```

For LocalDB use `-S "(localdb)\MSSQLLocalDB"` (and override the connection string as above). Or open the file in SSMS, Azure Data Studio or Visual Studio and execute it. It is safe to re-run: objects are created only if missing, and each demo row has a fixed ID and is inserted only if it is not already there (existing rows are never changed, so changes made through the API survive). To start again from clean demo data, drop the database first: `sqlcmd -S localhost -E -C -Q "DROP DATABASE IF EXISTS ProtectYou"` (this deletes everything in it).

Demo data: 3 adjusters, 6 claimants, 2 partner repairers, 8 policies in six markets (GBP, EUR, USD, SGD, AUD, INR), and 12 claims covering every status, with consistent history, payments (including Pending and Failed ones, which do not count as settled) and document metadata (no actual files). The amounts follow the API's status rules, and several claims are prepared for trying an action:

| Claim | Status | Try |
|---|---|---|
| `CLM-2026-0001` | Submitted | status → UnderReview (`200`) |
| `CLM-2026-0003` | UnderReview | approve 7,000 (= liability) → Approved |
| `CLM-2026-0004` | UnderReview | approve 16,500 (liability 22,000) → PartiallyApproved |
| `CLM-2026-0005` | UnderReview | no approved amount yet: assess, then approve up to 2,900 |
| `CLM-2026-0006` | PendingInformation | status → UnderReview (`200`) |
| `CLM-2026-0007` | Approved | nothing paid: a completed payment below 5,400 → PartiallySettled, of 5,400 → Settled |
| `CLM-2026-0008` | Approved | already paid in full: another completed payment → `409 PaymentLimitExceeded` |
| `CLM-2026-0009` | PartiallyApproved | 10,000 of 30,000 paid: a completed payment → PartiallySettled |
| `CLM-2026-0010` | PartiallySettled | 5,000 of 8,000 paid: a completed payment of 3,000 → Settled |
| `CLM-2026-0011`, `CLM-2026-0012` | Settled, Rejected | status change (`409 InvalidStatusTransition`) or payment (`409 PaymentNotAllowed`); terminal |

Any claim: `POST …/status` with Approved, PartiallyApproved, PartiallySettled or Settled → `400`.

Claim IDs follow the pattern `CA000000-0000-0000-0000-0000000000NN` (`NN` = the claim number's last two digits). Adjusters are `AD000000-0000-0000-0000-00000000000{1,2,3}`; `appsettings.Development.json` sets `DevelopmentUser:UserId` to the first (Priya Raman), so the status endpoint works with no extra setup. The demo data is for local development only; the integration tests never run it (they run only the top-level `database/*.sql` scripts). The numbered scripts remain the source of truth for the schema: a new numbered script must also be added to the setup script.

### macOS and Linux: SQL Server in Docker

LocalDB and Windows authentication are Windows-only. On macOS and Linux (or on Windows without a local instance), run SQL Server 2022 from `docker-compose.yml`:

```bash
cp .env.example .env     # then edit .env: set MSSQL_SA_PASSWORD (8+ characters, 3 of upper/lower/digit/symbol)
docker compose up -d
docker compose logs setup   # should end with the row counts of the demo data
```

- `sqlserver` is `mcr.microsoft.com/mssql/server:2022-latest` (Developer edition), published on host port **14333** (change it with `SQLSERVER_PORT` in `.env`) so it does not clash with a SQL Server already on 1433. Data is kept in the `protectyou-sqlserver` volume.
- `setup` is a one-shot service: once SQL Server reports healthy it runs `database/setup/ProtectYou_Setup.sql` with the `sqlcmd` inside the image, then exits. Re-run it at any time with `docker compose run --rm setup` (the script is idempotent). Without the setup service, the same thing by hand: `docker compose exec sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -i /dev/stdin < database/setup/ProtectYou_Setup.sql`.
- The password lives only in `.env`, which is git-ignored; `.env.example` holds a placeholder. Start from clean demo data with `docker compose down -v` (deletes the volume).

**Point the API at the container** with an environment variable, never in `appsettings*.json` (a SQL login needs a password):

```bash
export ConnectionStrings__DefaultConnection="Server=localhost,14333;Database=ProtectYou;User Id=sa;Password=<your MSSQL_SA_PASSWORD>;TrustServerCertificate=True;"
```

(PowerShell: `$env:ConnectionStrings__DefaultConnection = "…"`.) The environment variable overrides both `appsettings` files. The `https` launch profile needs the .NET development certificate: run `dotnet dev-certs https --trust` once (on Linux, `--trust` is not supported by every distribution; use the `http` profile on port 5239 and change `target` in `src/ProtectYou.Web/proxy.conf.json` to `http://localhost:5239` if the certificate cannot be trusted).

**Point the integration tests at the container** with a server connection string without a database:

```bash
export PROTECTYOU_TEST_SQLSERVER="Server=localhost,14333;User Id=sa;Password=<your MSSQL_SA_PASSWORD>;TrustServerCertificate=True;"
dotnet test ProtectYou.sln
```

Each run creates and drops its own `ProtectYou_IntegrationTests_<guid>` database in the container; the `ProtectYou` database is not touched.

**Apple Silicon:** Microsoft publishes the SQL Server Linux image for x64 only. `docker-compose.yml` pins `platform: linux/amd64`, so on an M-series Mac it runs under emulation: in Docker Desktop, enable *Use Rosetta for x86_64/amd64 emulation on Apple Silicon*. It is slower than native, and Microsoft does not support SQL Server under emulation; it is fine for this local demo, but it has **not** been tried on a Mac for this submission.

**Verification status:** Docker is not installed on the machine this was written on, so `docker compose up` has **not** been run. The compose file was checked only as valid YAML; the setup script it runs is the one verified against LocalDB, and it contains no Windows paths.

### Create the schema only

To create the tables without demo data in an existing database, run the numbered scripts in number order against the `ProtectYou` database. The scripts contain no `USE` statement, so the target database must be selected when running them (`-d ProtectYou`). This example targets `localhost`:

```powershell
Get-ChildItem database\*.sql | Sort-Object Name | ForEach-Object {
    sqlcmd -S localhost -E -C -b -d ProtectYou -i $_.FullName
}
```

**Upgrading a database created before Milestone 2:** run `database\007_Add_ClaimHistory_Reason.sql` (or simply re-run all scripts; they are idempotent). The API now reads and writes `ClaimHistory.Reason`, so claim details and status changes fail with a SQL error on a database without that column.

**Upgrading a database created before the idempotency and payment-status changes:** run `database\008_Create_ClaimPaymentIdempotency.sql` and `database\009_Add_ClaimHistory_PaymentStatus.sql` (or re-run all scripts). Without 008, payments sent with an `Idempotency-Key` fail; without 009, every payment status change fails on the history insert (and is rolled back, returning `500 UnexpectedError`). The setup script already includes both.

**Upgrading for consistent claim details:** run `database\010_Enable_Snapshot_Isolation.sql` against the `ProtectYou` database (or re-run all scripts). Without it, `GET /api/v1/claims/{claimId}` fails (SQL Server refuses a SNAPSHOT transaction, error 3952) and returns `500 UnexpectedError`. The setup script already includes it.

### Build and test

```powershell
dotnet build ProtectYou.sln
dotnet test ProtectYou.sln
```

The solution has three test projects: `ProtectYou.Application.Tests` needs no database; `ProtectYou.API.Tests` hosts the API against a throwaway LocalDB database; `ProtectYou.Infrastructure.Tests` contains both unit tests and SQL Server integration tests.

If an API instance is already running from `src/ProtectYou.API/bin`, `dotnet build` fails with `MSB3027`/`MSB3021` because the DLLs are locked. Stop that instance, or build to a separate output folder with `--artifacts-path`, for example `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` followed by `dotnet test ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts --no-build`.

The integration tests need a SQL Server instance. By default they use LocalDB (`(localdb)\MSSQLLocalDB`); set `PROTECTYOU_TEST_SQLSERVER` to a server connection string (without a database) to use another server. **On macOS and Linux it must be set**, because LocalDB does not exist there and the integration and API tests fail without it; the Docker container works (the exact value is in [macOS and Linux: SQL Server in Docker](#macos-and-linux-sql-server-in-docker)). Each run creates a uniquely named `ProtectYou_IntegrationTests_<guid>` database, runs the `database/` scripts twice (to prove they are re-runnable) and drops the database at the end. They never touch the `ProtectYou` database. The API tests use the same fixture and are also marked `Category=Integration`. To run only the unit tests (no SQL Server needed):

```powershell
dotnet test ProtectYou.sln --filter "Category!=Integration"
```

### Run the API

```powershell
dotnet run --project src/ProtectYou.API --launch-profile https
```

Swagger UI: `https://localhost:7097/swagger` (HTTP profile: `http://localhost:5239/swagger`). Database check: `GET /health`. Every endpoint, with request and response examples and error codes, is in [API Documentation](#api-documentation); ready-made requests are in `src/ProtectYou.API/ProtectYou.API.http`. The acting adjuster is `DevelopmentUser:UserId` in `src/ProtectYou.API/appsettings.Development.json` (or the `DevelopmentUser__UserId` environment variable); it defaults to a demo-data adjuster, so with a database made by the setup script nothing needs changing. With your own data, set it to the `UserId` of an adjuster in your database, otherwise every change returns `400` for `ActingUserId`. The endpoints need the full schema (scripts 001–010, or the setup script) in the configured database.

### Run the frontend

Start the API first (`https` profile, above), then:

```powershell
cd src/ProtectYou.Web
npm install
npm start
```

Open `http://localhost:4200`. The dev server forwards `/api/...` to `https://localhost:7097` (`proxy.conf.json`, development certificate accepted). Other commands, from `src/ProtectYou.Web`:

```powershell
npm run build                                          # production build to dist/protectyou-web
npx ng test --watch=false --browsers=ChromeHeadless    # unit tests
```

### Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `Cannot open database "ProtectYou" requested by the login. The login failed.` | The API connects to an instance that has no `ProtectYou` database: it was never created, or it was created on a different instance (for example in SSMS on `localhost` while the API uses LocalDB). | Run the setup script against the instance the connection string names, or point `ConnectionStrings__DefaultConnection` at the instance that has the database ([Database connection](#database-connection)). |
| The caseload shows dashes for claimant, adjuster and policy, amounts without a currency, and a notice that some claim details are unavailable | The running API is an old build from before those fields were added to the list. | Rebuild and restart the API: in Visual Studio stop, then start; or `dotnet run --project src/ProtectYou.API --launch-profile https`. Builds with `--artifacts-path` do not update `bin\Debug`. |
| `dotnet build` fails with `MSB3027` / `MSB3021` (files locked) | An API instance running from `src/ProtectYou.API/bin` holds the DLLs. | Stop that instance, or build to another folder with `--artifacts-path` ([Build and test](#build-and-test)). |
| The API's `https` profile cannot use a certificate, so the app's `/api` calls fail | The .NET development certificate is missing or not trusted. The Angular proxy itself accepts the development certificate (`"secure": false` in `proxy.conf.json`). | Run `dotnet dev-certs https --trust`. On Linux, if it cannot be trusted, run the `http` profile (port 5239) and change `target` in `src/ProtectYou.Web/proxy.conf.json` to `http://localhost:5239`. |
| The SQL Server container cannot start because port 1433 or 14333 is already in use | Another SQL Server or container already listens on that host port. The compose file publishes 14333, not 1433, so that it does not clash with a local SQL Server. | Set `SQLSERVER_PORT` in `.env` to a free port, and use the same port in `ConnectionStrings__DefaultConnection` and `PROTECTYOU_TEST_SQLSERVER`. |
| A status change, assessment, approval, payment or upload returns `400` with an `ActingUserId` error | `DevelopmentUser:UserId` is not an adjuster in this database (for example with your own data instead of the demo data). | Set `DevelopmentUser:UserId` (or `DevelopmentUser__UserId`) to the `UserId` of an adjuster. The demo adjusters are `AD000000-0000-0000-0000-00000000000{1,2,3}`. |
| `GET /api/v1/claims/{claimId}` returns `500 UnexpectedError` | The database does not allow SNAPSHOT transactions (script 010 not applied). | Run `database\010_Enable_Snapshot_Isolation.sql` against the database, or re-run the setup script. |

## Known Limitations

The ranked summary is in [Known gaps](#known-gaps). Out of scope for this submission and not built: repairer communication, authentication and per-adjuster caseloads, market modelling, claim type (motor/property), the adjuster filter, and sortable caseload columns. Detailed limitations of what is built, grouped by area:

### Security and access

- There is no authentication: every request acts as the configured development user (or, in Development, the adjuster named in `X-Adjuster-Id`). Any adjuster (not only the assigned one) may change a claim's status.
- `adjusterId` on `GET /api/v1/claims` is a client-supplied development filter, not authorization. Any caller can list every claim. See the endpoint documentation.

### Data and schema

- History entries written in quick succession (for example ApprovedAmount and Status on approval, or PaymentStatus and Status on a completion) can share an `ActionTakenOn` value; their order is then decided by the random `ClaimHistoryId`, not by write order. This also makes the integration test `Details_ReturnClaimAndRelatedData_OnlyForTheRequestedClaim` intermittently fail (observed once in three runs on 2026-12-13). Fix (not yet done): an increasing tie-breaker, for example a `BIGINT IDENTITY` sequence column on `ClaimHistory` used in the `ORDER BY`.
- Claim details now need `ALLOW_SNAPSHOT_ISOLATION ON` (script 010); a database without it fails the details read with `500`. With it on, every write also stores row versions in tempdb (small at these volumes; not measured). The seven queries are still separate round trips.
- `OPTION (RECOMPILE)` on the two claim-list queries trades a small compile cost per call for plans that fit the supplied filters. This has not been measured at volume.
- The schema scripts, including 007–010, have been verified only against the throwaway integration-test databases (created from scratch and re-run). Applying 007–010 to an existing `ProtectYou` database has **not** been verified (see Create the schema only).
- Demo data comes from a separate one-file setup script that repeats the numbered schema scripts; nothing automatically checks the two stay in step (the copy was compared column-for-column, constraint-for-constraint and index-for-index on 2026-12-13).
- The older repository list methods `GetClaimsByAdjusterAsync` and `GetClaimsByStatusAsync` are still unbounded (not paginated) and were deliberately left unchanged. The claim list endpoint uses the paginated `SearchAsync` instead.
- Random `Guid` (`NEWID`-style) clustered primary keys cause index fragmentation at scale. This is acceptable for the assessment's data volumes.
- `Policy.CurrencyCode` has no `CHECK` constraint, so the database accepts any three characters. Not changed (no schema change was requested); proposed: `CONSTRAINT CK_Policy_CurrencyCode CHECK (CurrencyCode LIKE '[A-Z][A-Z][A-Z]' COLLATE Latin1_General_BIN)` in a new numbered script plus the setup script. The frontend already treats a malformed code as missing.
- Demo claim CLM-2026-0009 is seeded PartiallyApproved although 10,000 of its 30,000 has already been paid, so the first payment write of any kind recalculates it to PartiallySettled (correct backend behaviour on inconsistent seed data). CLM-2026-0008 has a similar quirk (Approved but fully paid). The seed data was not changed.

### Claims workflow

- "Assessed" means an estimated liability above zero. Claims are created with an initial liability, so a claim can be approved without ever calling the assessment endpoint; requiring an explicit assessment would need a flag or history lookup.
- Exposure is per currency only: there is no exchange-rate data, so no total in one reporting currency, and no market breakdown (there is no market model). The list, the counts and the exposure are three separate requests, so a claim changing between them can make them disagree briefly.
- The claim list's sort order is fixed and cannot be changed by the client. `ClaimStatus` is serialized as a number, not a name.
- Claims are not linked to a repairer, and the details API returns only user IDs for history actors and document uploaders. Claim details therefore names the claimant and adjuster but shows anyone else, including partner repairers, as "Other user (ID)". Returning names for these IDs from the details query would fix it.
- There is no endpoint or screen to create a claim (first notice of loss); claims come from the demo data.
- A reason is optional when a claim is rejected; in production a rejection should require a recorded reason.

### Payments

- Completed and Failed payments are final: there is no reversal or refund flow.
- The `Idempotency-Key` header is optional, for backward compatibility. Without it, a blind retry is rejected by the row-version check (no duplicate), but a client that reloads the claim and resends can still record the payment twice. Making the key required is a one-line validator change once clients send it. Stored keys are never purged.
- Recording a payment that does not change the claim's status (pending, failed, or a completed one while already PartiallySettled) has no claim-history entry; the payment row itself is the record. Payment **status changes** are recorded (`FieldName = PaymentStatus`).

### Documents

- The demo-data documents (setup script) have metadata but no files, so downloading them returns `404 DocumentFileMissing` and the page says so. Uploaded files download normally.
- Documents cannot be deleted or replaced. The file write and the row insert are not one transaction: a failed insert deletes the file, but if the process stops between the two, an unreferenced file can remain (it is never listed or served).
- Uploaded files are checked by extension, declared MIME type, size and file signature only; there is no virus scanning and no check that the whole file is a valid PDF or image. A browser that declares a non-standard type (for example `image/jpg`) is refused with a `400`.
- Bodies above 11 MB are refused by the server's request limits before the service runs; that response was not exercised in a test (TestServer does not enforce the limit). Files between 10 and 11 MB get the service's `400`, which is tested.
- Documents uploaded in the same instant can be listed in either order (same tie-break issue as history). Downloads in the browser are held in memory as a `Blob` before saving, which is fine at 10 MB.

### Frontend

- The API serializes UTC timestamps without an offset. The frontend reads them as UTC (`apiTimestamp` pipe) on claim details; the caseload's "Opened" date still uses the plain date pipe, so near midnight it can show the neighbouring day. Serializing with a `Z` in the API would remove the need for the pipe.
- "Back to claims" returns to the plain caseload, not to the filters and page the adjuster came from (the browser's Back button does keep them).
- The caseload's counts and list are two separate requests (each its own query), so a claim changed between them can make them disagree briefly.
- A disabled "Mark completed" explains itself only through a tooltip (`title`), which keyboard and screen-reader users may not get; the API's message is shown if they could submit anyway.
- On narrow screens the payments table scrolls sideways inside its section rather than reflowing.

### Testing and verification

- The details endpoint has no API-level tests (the status endpoint has API tests for rejected financial statuses and one manual transition), and `DevelopmentUserContext` has no tests; their HTTP status codes and response shapes are checked manually against LocalDB. The assessment, approval, payment and history endpoints have API tests for one end-to-end flow and selected errors; their rules are covered in depth by the SQL Server integration tests.
- The endpoints have been verified with automated tests against throwaway LocalDB databases (SQL Server integration tests and `WebApplicationFactory` tests). The AI has **not** exercised the assessment, approval and payment endpoints manually against the `ProtectYou` database.
- The test projects use the xUnit template's package versions (xUnit 2.5.3), which pull in `System.Net.Http` 4.3.0 and `System.Text.RegularExpressions` 4.3.0, both flagged with High-severity advisories. They are test-only and not shipped with the API; upgrading the test packages is pending.
- The caseload was checked in a real browser (headless Chrome screenshots at 1440, 520 and 390 px wide, the latter rendered at Chrome's minimum of about 500 px) against an API built from this code and the `localhost` `ProtectYou` demo data, with read-only requests. There are no browser end-to-end tests.
- `PaymentService`, `ClaimService` and `DocumentService` are unit-tested with `HttpTestingController` (URLs, methods, bodies, headers). The claim details actions, payments included, were also driven end to end in headless Chrome against the real API and a throwaway LocalDB copy of the demo data (2026-12-13); the user's `ProtectYou` database was not used. Their DTOs were written from the backend classes by hand, and nothing generates or checks them automatically against the API contract.

### Operations

- Transient database errors (deadlock, timeouts) are returned as `503` for the client to retry; the server does not retry automatically. Deadlock classification is by error number and has not been provoked in a test (timeouts, unique violations and a missing database have).
- The `/health` endpoint has been verified as healthy against LocalDB in Development. The failure response (`503`) has not yet been observed against an unreachable server.
- LocalDB and Windows authentication are Windows-only; macOS and Linux use the Docker SQL Server (`docker-compose.yml`), which has not been run on this machine (Docker is not installed) and runs under emulation on Apple Silicon.
- The API has no CORS policy. The Angular frontend reaches it through the Angular dev-server proxy in development (verified on 2026-12-13 with read-only `GET` calls through the proxy); serving the frontend from a different origin would need a CORS policy in the API. The production environment assumes the API is served on the same origin as the app.
- An API process built before the list change returns no `claimantName`, `adjusterName`, `policyNumber` or `currencyCode`; the caseload then shows dashes, amounts without a currency and a notice, instead of guessing. **Rebuild and restart the API after pulling backend changes** (in Visual Studio: stop, then start, which rebuilds `bin\Debug`; or `dotnet run --project src/ProtectYou.API --launch-profile https`). Builds with `--artifacts-path` do not update `bin\Debug`.

### Refactors considered and not done

- **Audit columns (`CreatedBy` / `UpdatedBy`) on `Claim`:** not added. Every claim change made through the API is already recorded in `ClaimHistory` with the acting user (`ActionTakenBy`) and a UTC timestamp (`ActionTakenOn`, default `SYSUTCDATETIME()`). The columns would need a schema change and a backfill late in the assessment.
- **Running the claim-detail reads in parallel:** rejected. The reads share one connection inside a SNAPSHOT transaction so the response is one consistent view. One `SqlConnection` cannot run commands concurrently, and separate connections would lose that consistency. The better future option is a single round trip with Dapper `QueryMultiple`.
- **The history insert loop in `ClaimFinancialService`:** it inserts at most two entries inside one transaction, so it is not a performance issue. A multi-row insert is a possible tidy-up.
- **Reordering repository methods into CRUD order:** cosmetic; skipped to keep the diff focused.

### Known Limitation: Multi-Market Support

The assessment describes ProtectYou as operating across six markets. The current MVP uses a single shared claims schema without explicit market-level modelling.

Market-specific configuration, filtering, currency handling and access restrictions are deferred to a future iteration.

The current implementation does not claim to provide market-level data isolation or authorization. These capabilities would require an explicit market model and corresponding business rules.

## Future Scope (Roadmap)

The summary's [What I would tackle next](#what-i-would-tackle-next) lists the top five items. This is the full plan. Each item says what it is, why it matters, and the main design idea.

### Phase 1 — Multi-user system

- **Claim intake (first notice of loss).** *What:* `POST /api/v1/claims` and a claimant-facing form. *Why:* today a claim can only come from the demo data, so the workbench cannot receive new work. *Design:* validate the policy (active, incident date within the cover period) and assign an adjuster when the claim is created; the claim starts as Submitted with its first history entry.
- **Authentication and authorization.** *What:* sign-in with OpenID Connect (for example Entra ID) and the roles claimant, adjuster, partner repairer and supervisor; "my caseload" and the adjuster filter. *Why:* every access rule, and an adjuster's own workload, depends on knowing who the user is. *Design:* the Application layer only asks `IUserContext` for the user, so only `DevelopmentUserContext` is replaced, by one that reads the signed-in user's claims.
- **Role-based UI flows.** *What:* an adjuster workbench, a claimant portal and a repairer portal. *Why:* each role needs a different view of the same claims. *Design:* one Angular app with route areas and guards per role, sharing components and API services, before considering separate apps.

### Phase 2 — Complete the claims workflow

- **Partner repairer assignment and messaging.** *What:* assign a repairer to a claim, and a message thread per claim with read status. *Why:* the brief names repairer communication, and repairs drive most motor and property costs. *Design:* a claim–repairer link and a message table; repairer estimates feed `RepairerEstimateAmount`; notifications are sent asynchronously through a transactional outbox ([ADR 0007](docs/adr/0007-sync-vs-async.md)).
- **Information requests in Pending Information.** *What:* when moving a claim to Pending Information, the adjuster selects the documents or answers required. *Why:* the status says the claim is waiting, but not for what, and nobody is told. *Design:* request rows per claim; the claimant or repairer is notified and uploads against each request; when everything has arrived the claim returns to Under Review, or the adjuster is prompted to move it.
- **Rejection with a required reason.** *What:* a reason is mandatory when a claim is rejected, and a decision notice goes to the claimant. *Why:* a rejection without a recorded reason cannot be explained or defended later. *Design:* a validator rule on the status request for Rejected, and the notice sent through the outbox.
- **Supervisor approval limits (four-eyes rule).** *What:* approvals above an adjuster's authority go to a supervisor. *Why:* insurers limit how much one person can approve alone. *Design:* an authority limit per adjuster; an approval above it is recorded as pending supervisor sign-off instead of changing the claim's status.

### Phase 3 — Insurer realities

- **Markets and claim type (motor/property).** *What:* a market and a line of business on each claim. *Why:* the brief's six markets and two lines are not represented, so access, rules and reporting cannot differ by market. *Design:* per-market access, currency and rules; exposure per market, converted to a reporting currency with exchange rates.
- **Workload prioritisation.** *What:* days open, overdue and SLA flags, and a sortable caseload. *Why:* an adjuster needs to see which claims need attention first. *Design:* computed columns in the list query, and a validated sort parameter on `GET /api/v1/claims`.
- **Payment reversals and refunds.** *What:* undo a completed payment, or record money returned. *Why:* payments fail or are made in error after completion, and today Completed is final. *Design:* a reversing payment row linked to the original, so the settled amount is recalculated and the history stays complete.
- **Documents.** *What:* background virus scanning, cloud storage, and delete or replace with an audit record. *Why:* uploaded files come from outside, and a local folder does not scale or survive a server move. *Design:* scanning after upload with the document marked pending until it passes; cloud storage (for example Azure Blob) behind the existing `IDocumentStorage`.
- **Notifications by email or SMS.** *What:* messages to claimants, adjusters and repairers when a claim changes. *Why:* people currently have to check the workbench to learn anything. *Design:* written to the outbox in the same transaction as the claim change and sent by a background worker.

### Engineering foundations (alongside the phases)

- **Automated schema migrations.** *Why:* the numbered scripts are run by hand today. *Design:* DbUp running the existing numbered scripts in order and recording which have run.
- **A CI pipeline.** *Why:* builds and tests only run on a developer's machine. *Design:* build, all tests and a vulnerable-package check on every push.
- **Browser end-to-end tests.** *Why:* the main workflows are only checked in a browser by hand. *Design:* Playwright tests for the caseload, status, approval, payment and document flows.
- **An ordering column for `ClaimHistory` and `ClaimPayment`.** *Why:* entries with the same timestamp can appear in either order, which makes two integration tests fail intermittently. *Design:* an increasing column (for example `BIGINT IDENTITY`) used in the `ORDER BY`.
- **Observability and hosting.** *Why:* production support needs logs and traces that can be searched and followed across requests. *Design:* structured logging and OpenTelemetry tracing; a CORS policy and production hosting for the API and frontend.

## Assumptions

Recorded because the brief is deliberately underspecified. These were inferred, not specified.

- An adjuster would work a caseload scoped to the markets they are licensed for. This is not built: with no authentication or market model, every user sees every claim.
- Repairer communication is claim-scoped. There is no standalone inbox.
- Documents are immutable once attached; corrections mean attaching a new version.
- Claims are never deleted. `Rejected` and `Settled` are terminal statuses.
- Concurrent edits by multiple adjusters on one claim are realistic and handled with optimistic concurrency, not last-write-wins.
- Every foreign key column is `NOT NULL` except `ClaimHistory.ActionTakenBy`, because the approved schema marks only that one as nullable. This means every claim must have an adjuster (`AdjusterId`) when it is created.
- The numeric values of `PolicyStatus` (Active, Expired, Cancelled), `PaymentStatus` (Pending, Completed, Failed) and `ClaimHistoryField` were not specified and were chosen here. `ClaimStatus` values follow the lifecycle order. Persisted values must never be renumbered.
- `ClaimHistoryField` covers the claim fields that can change after creation. Payments and documents are recorded in their own tables, not as history entries; a payment appears in the history only through the settlement status change it causes.
- Financial assessment is allowed in UnderReview and PendingInformation only, and approval only from UnderReview (the lifecycle). Any adjuster may assess, approve and record payments, not only the assigned one; there are no approval authority limits.
- Creation timestamps are generated by the database in UTC (`SYSUTCDATETIME()`), not by the application.
- **Status-change decisions (Milestone 2).** The acting adjuster comes from `IUserContext` (a configured development user, with an optional `X-Adjuster-Id` override in Development), must exist and must be of type Adjuster; any adjuster may change any claim (supervision and reassignment are realistic, and nothing in the brief restricts it). These two choices were made by the user when asked. The reason is optional. History stores status **names**, not numbers, so the audit trail stays readable if enum values are ever displayed raw.
- **Amount requirements on approval and settlement statuses** (user decision when asked, Milestone 2): a status can only be Approved, PartiallyApproved, PartiallySettled or Settled when the amounts agree. **Superseded in part (user decision, 2026-12-13):** `POST …/status` no longer sets these statuses at all; they come only from the approval and payment endpoints, and the amount requirements are checked there as an invariant (`ClaimStatusInvariant`). This is a breaking change to `POST …/status` for those four values (`409` before, `400` now). One detail was chosen during implementation, not by the user: an approved amount of zero does not count as an approval, because approving nothing is effectively a rejection.