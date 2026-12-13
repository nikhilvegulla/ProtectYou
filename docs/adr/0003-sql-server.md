# ADR 0003: SQL Server

**Status:** Accepted · **Date:** 2026-12-12

## Context

Claims, policies, users, payments, documents and history form a graph of foreign keys. Status changes, approvals and payments must be transactional, and several adjusters may edit one claim.

## Decision

SQL Server, locally on `localhost` or LocalDB, with Windows authentication. The database enforces what it can (named CHECK and foreign-key constraints, unique keys, `ROWVERSION` on `Claim`); Application enforces cross-row rules inside transactions. The claim details read uses a SNAPSHOT transaction (script 010).

## Alternatives considered

- **PostgreSQL:** [TO CONFIRM] no recorded comparison. The README gives reasons for SQL Server (relational integrity, transactions, `rowversion` for optimistic concurrency, filtering and reporting as SQL problems, LocalDB as a zero-install local option) but does not weigh it against PostgreSQL.
- The stack itself was set by the engineering standards ("Database: SQL Server").

## Consequences

- `ROWVERSION`, row locks and snapshot isolation are available without extra work.
- LocalDB and Windows authentication are Windows-only. macOS and Linux use the SQL Server 2022 container in `docker-compose.yml` with a SQL login passed through an environment variable; the image is x64-only, so Apple Silicon runs it under Rosetta emulation.
- SQL Server error numbers are used to classify transient errors (see ADR 0006).

*Sources: README "Why SQL Server", "Database Design"; journal §3; standards §1.*
