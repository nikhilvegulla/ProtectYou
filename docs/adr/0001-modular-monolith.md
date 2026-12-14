# ADR 0001: Modular monolith with lightweight Clean Architecture

**Status:** Accepted · **Date:** 2026-12-12

## Context

The brief leaves open whether the backend is one service or several. The workbench is built by one person within a time cap, against one relational database, and must run locally without a deployment pipeline.

## Decision

One ASP.NET Core deployable, split into four projects with a fixed dependency direction:

- `ProtectYou.API` (host, controllers, error handling)
- `ProtectYou.Application` (services, validators, business rules, repository and unit-of-work interfaces)
- `ProtectYou.Core` (entities and enums, no dependencies)
- `ProtectYou.Infrastructure` (Dapper repositories, SQL, file storage)

No CQRS, MediatR or event bus. The engineering standards state it directly: "A modular monolith is sufficient. Do not introduce microservices, CQRS, MediatR, event buses, or other architectural patterns without a concrete requirement." Microservices are listed as out of scope.

## Alternatives considered

- **Microservices** (for example claims, payments, documents): rejected. The README calls distributed services "unjustified complexity for a single-team, single-database tool".
- **A single project without layers:** simpler for a two-page app, but HTTP, business rules and SQL would mix. The layers keep the claim rules testable without a database or web host, which the rule tests rely on.

## Consequences

- One process to run, debug and test; transactions span claims, payments and history without distributed coordination.
- Business rules live in one place (Application), so SQL and HTTP concerns cannot leak into them; Application has no dependency on Dapper or SQL Server.
- No independent scaling or deployment of parts. If a part had to be split later, the Application interfaces are the seams. No split is planned. If load or team ownership ever demanded one, the first candidates would be document storage and repairer messaging: they have their own data and could run asynchronously (ADR 0007).

*Sources: README "Solution Architecture"; journal §4 "Architecture Decisions"; standards §1–2 and §11 (scope).*
