# Architecture Decision Records

Short records of decisions already taken in this repository. Each gives the context, the decision, the alternatives considered and the consequences. Reasoning is taken from the README, the AI Working Journal and the engineering standards (`.cursor/skills/protectyou-engineering-standards/SKILL.md`); where no source records the reasoning, the text says **[TO CONFIRM]**.

| # | Decision | Status |
|---|---|---|
| [0001](0001-modular-monolith.md) | Modular monolith with lightweight Clean Architecture | Accepted |
| [0002](0002-dapper-hand-written-sql.md) | Dapper and hand-written SQL | Accepted |
| [0003](0003-sql-server.md) | SQL Server | Accepted |
| [0004](0004-angular-19.md) | Angular 19 | Accepted |
| [0005](0005-concurrency-and-idempotency.md) | Optimistic concurrency with `rowversion`; idempotent payment recording | Accepted |
| [0006](0006-error-contract.md) | ProblemDetails with a stable `code`; `503` for transient database errors | Accepted |
| [0007](0007-sync-vs-async.md) | Synchronous operations today; candidates for asynchronous work | Accepted |
