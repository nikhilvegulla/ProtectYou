# ADR 0007: Synchronous operations today; candidates for asynchronous work

**Status:** Accepted · **Date:** 2026-12-13

## Context

The brief asks which operations need to be synchronous and which can be asynchronous. Every operation built so far changes claim state that the adjuster acts on immediately (the status, amounts, payments or documents shown after the action).

## Decision

Every API operation completes within its HTTP request; there is no queue, background worker or event bus.

- **Synchronous by design:** claim status changes, financial assessment, approval, payment recording and payment status changes. Each validates against current state and writes the claim, its payments and history in one transaction, so the response can return the new status, totals and `rowVersion`. Document upload is also synchronous: the file is checked and stored, then its record inserted, before the response.
- **Reads** (caseload, counts, details, history, documents) are synchronous queries.

Candidates to become asynchronous when they are built, in the order I would build them:
- **Notifications** (email or SMS to claimants or adjusters): out of scope now ("Real email or SMS integration"); they would follow a committed change, outside the transaction.
- **Repairer messaging:** not built; delivery to an external repairer would not block the adjuster's action.
- **Document scanning:** uploads are checked by type, size and signature only, with no virus scan; a scan would run after upload, with the document marked pending until it passes.

## Alternatives considered

- **An event bus or background processing now:** excluded by the standards ("Do not introduce … event buses … without a concrete requirement"); no current feature needs one.

## Consequences

- Simple to reason about: a successful response means the change is committed.
- Long-running work (scanning, external delivery) would add latency to requests if done inline; introducing it would need an outbox or queue so that the claim transaction and the side effect cannot disagree. Preferred mechanism: a transactional outbox, meaning an outbox table written in the same transaction as the claim change and processed by an ASP.NET Core `BackgroundService`. A message broker (for example Azure Service Bus or RabbitMQ) only when more than one service consumes the events.

*Sources: README "Scope" (real-time push, email/SMS out of scope), Known Limitations (no virus scanning); standards §2 and §11.*
