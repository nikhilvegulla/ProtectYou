# ADR 0006: Error contract: ProblemDetails with a stable code, and 503 for transient database errors

**Status:** Accepted · **Date:** 2026-12-13

## Context

The frontend must react to specific failures (a concurrency conflict, a payment limit, a missing file) without parsing message text, and unexpected errors must never leak SQL, connection strings or stack traces. Database failures differ: a deadlock or timeout is worth retrying, a broken invariant is not.

## Decision

- **Expected outcomes are values:** services return `ServiceResult` (Invalid, NotFound, Conflict); the controller maps them to `400` `ValidationProblemDetails` (errors keyed by field) and `404` / `409` `ProblemDetails` with a stable `code` extension (for example `ConcurrencyConflict`, `PaymentLimitExceeded`, `DocumentFileMissing`).
- **Everything else is handled once:** `GlobalExceptionHandler` logs the exception and returns `ProblemDetails` without internal detail, in every environment. SQL Server errors are classified in Infrastructure: deadlock or timeout → `503 TransientDatabaseError` with `Retry-After: 1`; cannot connect → `503 DatabaseUnavailable` with `Retry-After: 30`; unique violation → `409 DuplicateRecord`; anything else → `500 UnexpectedError`. Every body has a `traceId`.
- **No server-side retry:** a retry inside the server would re-run business checks the client has not seen, so the client decides (payments can be retried safely with their idempotency key).
- The frontend's error interceptor turns every failure into one typed `ApiError`, preserving `code`, field errors, `traceId` and `Retry-After`, and shows nothing automatically.

## Alternatives considered

- **Automatic server retries of transient errors:** rejected for the reason above.
- **Exceptions for expected outcomes:** [TO CONFIRM] not recorded as discussed; the `ServiceResult` pattern was part of the API conventions from Milestone 1.

## Consequences

- Clients switch on `code`, not text; adding a code is additive.
- The same `500` body in Development and Production (tested), so behaviour does not change between environments.
- Deadlock classification is by error number and has not been provoked in a test.

*Sources: README "Error handling", error code table; journal "Centralized error handling", "Error-handling review and consistent claim details"; standards §7 (frontend errors).*
