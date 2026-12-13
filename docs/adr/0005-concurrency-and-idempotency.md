# ADR 0005: Optimistic concurrency with rowversion, and idempotent payment recording

**Status:** Accepted · **Date:** 2026-12-13

## Context

Several adjusters can work on one claim, so a write based on stale data must not silently overwrite another. Payments are the riskiest write: a retried request could record a payment twice, and two simultaneous payments could each pass the "not above the approved amount" check. Payment references come from external systems and may repeat or be missing.

## Decision

- **Optimistic concurrency:** every claim change sends the claim's `rowVersion`; the update succeeds only if it still matches, otherwise `409 ConcurrencyConflict` and the client reloads. Last-write-wins is ruled out by assumption.
- **Payment aggregate lock:** recording or completing a payment locks the claim row for the whole transaction, so the completed-payment total is read, checked and updated by one writer at a time. Payment, settlement status and history are written in that one transaction.
- **Idempotency:** an optional `Idempotency-Key` header on `POST …/payments`. A new `ClaimPaymentIdempotency` table (script 008) with primary key `(ClaimId, IdempotencyKey)` stores the original response. The same key with the same amount, status and reference replays it (`Idempotent-Replayed: true`); the same key with a different payload is `409 IdempotencyKeyReused`.

## Alternatives considered

- **A unique payment reference:** rejected; references are external, may repeat or be missing, and a constraint cannot return the original result.
- **Idempotency columns on `ClaimPayment`:** rejected in favour of a separate table, so the payment row stays a domain record.
- **Row version alone for payments:** not enough; the cross-row total needs the claim-row lock.

## Consequences

- No silent overwrites; the client must handle `409` (the UI offers "Reload claim").
- A payment retry with the same key never creates a second payment; concurrent same-key requests are serialized by the claim lock.
- The key is optional for backward compatibility, so a client that reloads and resends without one can still duplicate. Stored keys are never purged.

*Sources: README "POST …/payments", Known Limitations, Assumptions; journal "Payment idempotency", "Payment status lifecycle", "Milestone 3".*
