# ProtectYou — Claims Workbench

A fullstack **Claims Workbench** for ProtectYou Insurance: a unified interface for claims adjusters to manage their caseload, review claim details, update claim status, attach documents, and communicate with partner repairers.

**Stack:** ASP.NET Core (.NET 8) · Dapper · SQL Server (LocalDB) · Angular

> **Status: Solution scaffolding only.** The .NET solution and project structure are in place and build successfully. No business functionality, database schema, API endpoints or frontend exist yet. Everything below marked **(Planned)** is design intent, not implemented behaviour.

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

## Problem Statement

ProtectYou Insurance processes **motor and property claims across six markets**. Claims adjusters currently work from a fragmented mix of legacy screens, spreadsheets and email threads. The business wants a modern Claims Workbench to replace that patchwork.

### Technology constraints from the brief

| Area | Constraint | Choice |
|---|---|---|
| **Backend** | C#/.NET or Java/Spring Boot | ASP.NET Core (.NET 8) |
| **Frontend** | Any, must be justified | Angular (Planned) |
| **Database** | Any, must be justified | SQL Server (LocalDB for local dev) |
| **Deployment** | No pipeline required | None — local only |
| **Runtime** | Must run locally | SQL Server LocalDB, no containers |

---

## Technology Stack

| Layer | Technology | Status |
|---|---|---|
| Runtime / target framework | .NET 8 (`net8.0`) | In place |
| Web API | ASP.NET Core Web API (controllers) | In place (no endpoints yet) |
| API documentation | Swashbuckle.AspNetCore 6.6.2 (Swagger / OpenAPI) | In place |
| Data access | Dapper 2.1.100 | Package installed, no repositories yet |
| SQL Server driver | Microsoft.Data.SqlClient 7.1.2 | Package installed, no connection code yet |
| Database | SQL Server LocalDB | Planned |
| Frontend | Angular | Planned |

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

### Why Angular (Planned)

- The workbench is a line-of-business app with deep routes and heavy forms. Angular's DI, router guards/resolvers and typed reactive forms match that shape.
- TypeScript end-to-end, paired with a client generated from the API's OpenAPI document.
- RxJS suits filtered, debounced caseload queries and polled message threads.

Trade-off accepted: heavier than React or Svelte for a small app, but the structure pays off for a form-heavy internal tool.

---

## Solution Architecture

A lightweight Clean Architecture inside a **modular monolith**: one deployable with clear internal seams. Distributed services would be unjustified complexity for a single-team, single-database tool.

### Solution layout (current)

```
ProtectYou/
├── ProtectYou.sln
├── README.md
├── docs/
│   └── AI-WORKING-JOURNAL.md
└── src/
    ├── ProtectYou.API/
    │   ├── Controllers/
    │   ├── Middleware/
    │   ├── Extensions/
    │   └── Program.cs
    ├── ProtectYou.Application/
    │   ├── Interfaces/
    │   ├── Services/
    │   ├── DTOs/
    │   └── Validators/
    ├── ProtectYou.Core/
    │   ├── Entities/
    │   ├── Enums/
    │   └── Constants/
    └── ProtectYou.Infrastructure/
        ├── Data/
        ├── Repositories/
        └── Extensions/
```

The `ProtectYou/` folder at the root holds the original Visual Studio Web API template project. It is no longer part of the solution and can be deleted.

Planned additions: `src/ProtectYou.Web/` (Angular) and a `tests/` folder.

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

---

## Planned Functional Modules

All modules below are **(Planned)**. None are implemented yet.

| Module | Capability |
|---|---|
| **Caseload management** | Adjuster sees and filters their assigned claims |
| **Claim detail** | Full view of a single claim and its history |
| **Status transitions** | Move a claim through an explicit, validated lifecycle |
| **Document attachment** | Upload and associate documents with a claim |
| **Repairer communication** | Claim-scoped message threads with partner repairers |

### Planned cross-cutting design

- **Multi-market:** market is a first-class dimension on `Claim` (currency, locale, claim-type availability). Single schema with a `MarketId` discriminator plus row-level filtering; adjusters are scoped to the markets they are licensed for.
- **Claim status:** an explicit state machine in the domain layer with validated transitions, not a free-text field. Status history is append-only.
- **No hard deletes:** closure and cancellation are statuses.
- **Concurrency:** optimistic concurrency via `rowversion`.

### Scope decisions (Planned)

Deliberately out of scope, and why:

- **Real authentication:** adjuster identity will be stubbed. The interesting problem is the claims domain, not re-implementing OIDC.
- **Cloud blob storage:** documents go to local disk behind an abstraction.
- **Real-time push:** messages will poll rather than use SignalR.
- **Full i18n:** market config exists in the model, but the UI ships in English.

---

## API Documentation

> **Placeholder.** No endpoints are implemented yet.

Planned contract:

- REST over JSON, versioned at `/api/v1`.
- Resources: `/claims`, `/claims/{id}`, `/claims/{id}/status`, `/claims/{id}/documents`, `/claims/{id}/messages`.
- Status changes are a **transition command**, not a `PATCH` of a status field; the server validates legality.
- Pagination, filtering and sorting on `/claims`.
- Errors as RFC 7807 `ProblemDetails`.
- OpenAPI document served by Swagger UI at `/swagger` in Development.

## Database Design

> **Placeholder.** No tables, scripts or seed data exist yet.

Candidate entities, to be refined during implementation:

| Entity | Notes |
|---|---|
| `Claim` | Root aggregate. Reference number, type (Motor/Property), status, market, value, dates |
| `Policy` | The policy a claim is made against; policyholder details |
| `Adjuster` | Assignee; scoped to one or more markets |
| `ClaimStatusHistory` | Append-only audit of every transition, with actor and timestamp |
| `Document` | Attachment metadata; file stored on local disk |
| `Repairer` | Partner organisation |
| `MessageThread` / `Message` | Adjuster–repairer communication, scoped to a claim |
| `Market` | Six reference rows: currency, locale, config |

## Setup Instructions

> **Placeholder.** Database and frontend steps will be added as they are implemented.

What works today:

### Prerequisites

- Windows (LocalDB is Windows-only)
- .NET SDK capable of targeting .NET 8 (verified with SDK 9.0.301)
- SQL Server LocalDB (Planned, not yet used)
- Node.js and Angular CLI (Planned, not yet used)

### Build

```powershell
dotnet build ProtectYou.sln
```

### Run the API

```powershell
dotnet run --project src/ProtectYou.API --launch-profile https
```

Swagger UI: `https://localhost:7097/swagger` (HTTP profile: `http://localhost:5239/swagger`). No endpoints exist yet, so the document is empty.

## Known Limitations

> **Placeholder.** Will be expanded as implementation progresses.

- No business functionality, endpoints, database schema or frontend yet.
- No automated tests yet.
- LocalDB-based setup will be Windows-only.

## Assumptions

Recorded because the brief is deliberately underspecified. These were inferred, not specified.

- An adjuster works a caseload scoped to the markets they're licensed for; they do not see global claim volume.
- Claim status transitions are constrained; not every status is reachable from every other.
- Repairer communication is claim-scoped. There is no standalone inbox.
- Documents are immutable once attached; corrections mean attaching a new version.
- Claims are never deleted. Closure and cancellation are statuses.
- Concurrent edits by multiple adjusters on one claim are realistic and handled with optimistic concurrency, not last-write-wins.
