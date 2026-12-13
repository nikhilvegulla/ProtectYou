# ADR 0002: Dapper and hand-written SQL

**Status:** Accepted · **Date:** 2026-12-12

## Context

The adjuster's main screen is a caseload: a filter-heavy, paginated query (status, adjuster, date range, claim-number search) with counts. Claim writes need explicit transactions, row locks for payments and optimistic concurrency.

## Decision

Data access uses Dapper with parameterized, hand-written SQL kept in one static query class per table (`Infrastructure/Queries`). Repositories map internal `Db` row models to Core entities (AutoMapper for that mapping only). A scoped `ProtectYouDbContext` owns one connection and at most one transaction per request; the unit of work exposes it to Application. Schema changes are numbered, re-runnable SQL scripts in `database/`.

## Alternatives considered

- **EF Core:** the first README draft named it. The solution setup specified Dapper instead, and the README states the reason: "Dapper keeps SQL explicit … hand-written SQL makes the indexes and query shape visible and reviewable."
- **AutoMapper for everything:** excluded at first, then adopted only for database-model mapping; response DTOs are mapped by hand.

## Consequences

- Query shape, indexes and locking hints (`UPDLOCK` for payments, `OPTION (RECOMPILE)` for the list) are visible and reviewable.
- No migrations or change tracking: schema scripts, the setup script and concurrency checks are written by hand, and nothing checks automatically that the setup script stays in step with the numbered scripts.
- AutoMapper brought version and licence constraints (15.1.4 pinned; 16.x pulls .NET 10 libraries).

*Sources: README "Why Dapper", "Data access"; journal §3, "Database models and AutoMapper".*
