---
name: protectyou-engineering-standards
description: Engineering standards and mandatory AI coding instructions for the ProtectYou Claims Workbench (ASP.NET Core Web API, C#, Dapper, SQL Server, Angular 19, modular monolith). Covers project responsibilities and dependency direction, C# and API conventions, SQL Server and Dapper rules, claim lifecycle and financial business rules, Angular standards, security, testing, AI Working Journal updates, scope control and definition of done. Use before creating, modifying, reviewing or testing any code, SQL, configuration or documentation in the ProtectYou repository.
---

# ProtectYou — Engineering Standards & AI Coding Instructions

## 1. Purpose

This file defines the engineering standards for the ProtectYou Claims Workbench.

All developers and AI coding assistants must follow these guidelines when creating, modifying, reviewing, or testing code.

The goal is to deliver a maintainable, reliable, and understandable full-stack application without unnecessary complexity.

**Project stack**
- Frontend: Angular 19
- Backend: ASP.NET Core Web API
- Language: C#
- Database: SQL Server
- Data access: Dapper
- Architecture: Modular monolith with layered project separation

---

## 2. Core Engineering Principles

Follow these principles throughout development:

1. Prefer simple, readable, maintainable solutions.
2. Follow SOLID principles where they provide practical value.
3. Avoid premature optimization and unnecessary abstractions.
4. Do not duplicate business logic across layers.
5. Keep methods focused on a single responsibility.
6. Use meaningful names for classes, methods, variables, and files.
7. Prefer explicit code over clever or unnecessarily compact implementations.
8. Do not introduce dependencies without a clear justification.
9. Do not change existing behavior without understanding its impact.
10. Do not implement features outside the agreed assessment scope unless explicitly requested.

**Important:** Do not overengineer this application. A modular monolith is sufficient. Do not introduce microservices, CQRS, MediatR, event buses, or other architectural patterns without a concrete requirement.

---

## 3. Solution Architecture

Maintain the following project responsibilities:

### ProtectYou.API
Responsible for:
- HTTP endpoints and controllers.
- Request and response handling.
- Middleware.
- Dependency injection configuration.
- API-level exception handling.
- Swagger/OpenAPI configuration.

Controllers must remain thin. They should delegate business operations to application services.

### ProtectYou.Application
Responsible for:
- Application services and use cases.
- Service interfaces.
- Request and response DTOs.
- Input validation.
- Business workflow orchestration.

Do not put SQL queries or HTTP-specific logic here.

### ProtectYou.Core
Responsible for:
- Domain entities.
- Enums.
- Domain constants.
- Core business rules that belong to the domain.

This project must not depend on other projects or infrastructure libraries.

### ProtectYou.Infrastructure
Responsible for:
- Dapper repositories.
- SQL queries.
- Database connections.
- Repository implementations.
- Database-related configuration.

Do not put business workflow logic in repositories.

### Dependency direction

Maintain these references:

- API → Application and Infrastructure
- Application → Core
- Infrastructure → Application and Core
- Core → No other project

Do not introduce circular project dependencies.

---

## 4. Backend Coding Standards — C# / ASP.NET Core

### Naming conventions

- Use PascalCase for classes, methods, properties, and enums.
- Use camelCase for local variables and method parameters.
- Use meaningful names instead of abbreviations.
- Use `Async` suffix for asynchronous methods.
- Use descriptive DTO names, such as `UpdateClaimStatusRequest`.

### General coding rules

- Use dependency injection instead of manually creating service dependencies.
- Use constructor injection.
- Use `async` and `await` for asynchronous I/O operations.
- Avoid `.Result`, `.Wait()`, and unnecessary blocking calls.
- Use nullable reference types appropriately.
- Avoid unnecessary static classes and global state.
- Use constants or enums instead of unexplained magic values.
- Keep methods small and focused.
- Avoid methods with excessive parameters; introduce a request object when appropriate.
- Use cancellation tokens for asynchronous API and database operations where practical.

### API design

- Follow REST conventions.
- Use appropriate HTTP methods:
  - GET — Retrieve data.
  - POST — Create resources or execute operations.
  - PUT/PATCH — Update resources.
  - DELETE — Delete resources when deletion is part of the business requirements.
- Return appropriate HTTP status codes:
  - 200 — Successful retrieval or update.
  - 201 — Resource created.
  - 204 — Successful operation without response content.
  - 400 — Invalid request.
  - 404 — Resource not found.
  - 409 — Business rule or state conflict.
  - 500 — Unexpected server error.
- Use DTOs instead of exposing database entities directly.
- Validate incoming requests.
- Keep response structures consistent.
- Do not expose stack traces, SQL queries, or internal exception details to clients.

### Error handling and logging

- Implement centralized exception handling.
- Return consistent error responses.
- Log unexpected exceptions with useful context.
- Do not silently swallow exceptions.
- Do not use exceptions for normal business validation.
- Avoid logging sensitive personal information.

---

## 5. Database Standards — SQL Server and Dapper

### Database design

- Use primary keys and foreign keys appropriately.
- Define appropriate unique constraints.
- Use `NOT NULL` for mandatory fields.
- Use appropriate SQL Server data types.
- Use `DECIMAL(18,2)` for monetary values.
- Use `DATETIME2` for timestamps and `DATE` for date-only values.
- Use `NVARCHAR` for text fields where appropriate.
- Add indexes based on actual query and filtering requirements.
- Avoid unnecessary indexes.

### Dapper standards

- Always use parameterized SQL queries.
- Never concatenate user input into SQL statements.
- Use `DynamicParameters` when multiple parameters are required.
- Keep SQL queries readable.
- Use repository classes for database access.
- Avoid embedding SQL queries in controllers or application services.
- Use asynchronous Dapper methods where available.

### Transactions

Use database transactions when multiple operations must succeed or fail together.

Examples:
- Updating a claim and inserting its claim history.
- Recording a payment and recalculating the claim settlement status.

Do not leave partially completed business operations.

### Database query performance

- Avoid `SELECT *`.
- Retrieve only required columns.
- Implement server-side pagination for claim lists.
- Avoid N+1 query patterns.
- Review query execution plans if performance becomes a concern.

---

## 6. Claims Workbench — Business Rules

These rules are critical. Do not change them without explicitly discussing the impact.

### Claim lifecycle

Supported statuses:

- Submitted
- UnderReview
- PendingInformation
- Approved
- PartiallyApproved
- Rejected
- PartiallySettled
- Settled

Valid transitions:

| Current status | Allowed next status |
|---|---|
| Submitted | UnderReview |
| UnderReview | PendingInformation, Approved, PartiallyApproved, Rejected |
| PendingInformation | UnderReview |
| Approved | PartiallySettled, Settled |
| PartiallyApproved | PartiallySettled, Settled |
| PartiallySettled | Settled |
| Rejected | None |
| Settled | None |

Enforce transitions in the backend. Do not rely on frontend restrictions alone.

### Financial rules

- `ClaimedAmount` represents the original amount requested.
- `RepairerEstimateAmount` represents the repairer's current estimate.
- `EstimatedLiability` represents the adjuster's current assessment.
- `ApprovedAmount` represents the formally approved amount.
- `SettledAmount` must be calculated from completed payments.
- `RemainingAmount = ApprovedAmount - SettledAmount`.

Rules:

1. Estimated liability must be non-negative.
2. Approved amount cannot exceed estimated liability.
3. Approved amount must not exceed the claimed amount.
4. Completed payments must not exceed the approved amount cumulatively.
5. Pending and failed payments must not contribute to settled amount.
6. A claim is PartiallySettled when completed payments are greater than zero but less than the approved amount.
7. A claim is Settled when completed payments equal the approved amount.
8. Payment calculations and related status updates must be transactionally consistent.

### Approval status

- If ApprovedAmount equals EstimatedLiability, use Approved.
- If ApprovedAmount is lower than EstimatedLiability, use PartiallyApproved.

Do not confuse approval status with payment settlement status.

### Audit history

- Record meaningful business changes in ClaimHistory.
- Capture the action, previous value, new value, timestamp, and acting user where applicable.
- Claim updates and their corresponding history entries should be saved in the same transaction.
- Do not create history records for irrelevant technical or UI changes.

---

## 7. Angular Frontend Engineering Standards

These standards apply to the Angular frontend (`src/ProtectYou.Web/`). They replace the earlier feature-first folder suggestion (`core/`, `shared/`, `features/`); all other earlier frontend guidance is kept below. The backend standards in sections 3–6 are unchanged and remain authoritative: **the frontend never enforces business rules on its own** (see 7.12).

**Technology:** Angular 19 · TypeScript strict mode (`"strict": true` plus Angular's `strictTemplates`, `strictInjectionParameters`, `strictInputAccessModifiers`) · standalone components · typed Reactive Forms · RxJS · signals for local UI state · SCSS. No NgRx or other state-management library unless a demonstrated requirement justifies it. No UI component library or other package without a documented reason.

### 7.1 Folder structure

Primary folders under `src/app/` (type-first at the top level, grouped by business entity or feature inside):

```text
src/app/
├── components/            All components (routed pages and their children)
│   ├── claims/            claim-list-page/, claim-details-page/, claim-status-form/, ...
│   ├── payments/
│   ├── documents/
│   └── shared/            Components with genuine reuse across features
├── models/                All interfaces, DTOs, types and enums
│   ├── claim/             claim-details.dto.ts, claim-status.enum.ts, ...
│   ├── payment/
│   ├── document/
│   ├── user/
│   └── common/            api-error.model.ts, paged-result.dto.ts, ...
├── services/              api.service.ts, claim.service.ts, payment.service.ts, ...
├── pipes/                 claim-status-label.pipe.ts, ...
├── interceptors/          error.interceptor.ts
├── guards/                Only when needed (for example an unsaved-changes guard); no auth guards
├── layouts/               Application shell (header, navigation, main region)
├── app.component.ts
├── app.config.ts          provideRouter, provideHttpClient(withInterceptors([...]))
└── app.routes.ts
src/environments/          environment.ts, environment.development.ts (ng generate environments)
```

Rules:
- Every component lives under `components/`; every model, DTO, interface, type and enum under `models/`; every application service under `services/`; every custom pipe under `pipes/`.
- One component per folder: `components/claims/claim-list-page/claim-list-page.component.{ts,html,scss,spec.ts}`.
- Routed components use the `-page` suffix and are lazy-loaded with `loadComponent` in `app.routes.ts`. Child components have no suffix beyond `.component`.
- `components/shared/` only holds components reused by at least two features; do not move something there in anticipation of reuse.
- Do not create empty folders or placeholder files to satisfy the structure; create a folder when its first real file is added.

### 7.2 Models and DTOs

- DTOs mirror the backend contract exactly and are named `<backend contract name>Dto`, so each maps one-to-one to a backend class: `ClaimDetailsDto`, `ClaimListItemDto`, `PagedResultDto<T>`, `UpdateClaimStatusRequestDto`, `ClaimStatusUpdateResultDto`, `RecordPaymentRequestDto`, `RecordPaymentResultDto`, `UpdatePaymentStatusRequestDto`, `PaymentStatusUpdateResultDto`.
- Files: `<name>.dto.ts` for API contracts, `<name>.enum.ts` for enums, `<name>.model.ts` for frontend-only shapes (form values, view models, `ApiError`). Create a model only when it genuinely differs from a DTO; never duplicate a DTO.
- Declare DTOs as `interface` (or `type` for unions), with `readonly` properties for response DTOs.
- **Enums are numeric.** The API serializes enums as numbers, so enums declare the backend's explicit values: `export enum ClaimStatus { Submitted = 1, UnderReview = 2, ... }`. Display names come from a pipe, never from `ClaimStatus[value]` in templates.
- **Dates** are `string` (ISO 8601) in DTOs and are formatted for display with Angular's `DatePipe` or a custom pipe; do not convert them inside services.
- **Money** is `number` as returned by the API. The frontend never recalculates settled or remaining amounts, limits or statuses; it displays the backend's values with `CurrencyPipe` and the policy's `currencyCode`.
- **`rowVersion`** is the backend's base64 string. Keep it with the loaded claim and send it back unchanged with every change request; never parse or modify it.
- Optional backend fields are `T | null` (the API returns `null`), not `T | undefined`.

### 7.3 API service architecture

- `services/api.service.ts` declares an `abstract class ApiService` that wraps `HttpClient`:
  - `protected readonly http = inject(HttpClient);`
  - `protected readonly baseUrl = environment.apiBaseUrl;` (no hardcoded URLs anywhere else).
  - Protected, generic, strongly typed methods, for example `protected get<TResponse>(path: string, params?: HttpParams): Observable<TResponse>` and `protected post<TRequest, TResponse>(path: string, body: TRequest, headers?: HttpHeaders): Observable<TResponse>`.
  - Implement only the HTTP verbs an endpoint actually uses (currently GET, POST and PUT). Add PATCH or DELETE when an endpoint needs it.
  - No entity-specific logic, no error handling (that is the interceptor's job) and no `any`.
- One entity service per backend resource, each `@Injectable({ providedIn: 'root' })` and extending `ApiService`: `ClaimService`, `PaymentService`, `DocumentService`, `UserService`. Create each only when its backend endpoints exist (documents and users have no API yet); no placeholder methods.
- Entity services build paths and query parameters, set headers that belong to the operation (for example `Idempotency-Key`) and return the typed result. They hold no UI state.
- Components never inject `HttpClient` and never call `ApiService` methods directly; all API calls go through entity services.

### 7.4 Explicit return types

- Every public method of every service declares an explicit return type. HTTP operations return `Observable<T>` with a concrete DTO type:

```typescript
getClaimById(claimId: string): Observable<ClaimDetailsDto>

updateClaimStatus(
    claimId: string,
    request: UpdateClaimStatusRequestDto
): Observable<ClaimStatusUpdateResultDto>
```

- Never `Observable<any>`, `Promise<any>`, `Observable<object>` or untyped `HttpClient` calls. Request and response DTOs are defined in `models/`.

### 7.5 Components

- Standalone components with `changeDetection: ChangeDetectionStrategy.OnPush`.
- Use `inject()` for dependencies; signal-based `input()`, `output()` and `model()` for component APIs.
- Components handle presentation and user interaction only. Business logic and API communication belong in services; no business logic in templates (no calculations, no status-transition decisions).
- Use signals (`signal`, `computed`) for simple local UI state (selected tab, dialog open, loading flag).
- Use RxJS for asynchronous streams and API orchestration. Prefer the `async` pipe or `toSignal()`; where a subscription is unavoidable, end it with `takeUntilDestroyed()`. Avoid manual `subscribe` calls that are not needed, and never nest subscriptions.
- Use built-in control flow: `@if`, `@for`, `@switch` (not `*ngIf`, `*ngFor`). Every `@for` uses `track` with a stable identifier (`track claim.claimId`), never `$index` for API data.
- Every data-driven view handles loading, error, empty and success states explicitly.

### 7.6 Forms

- Use typed Reactive Forms (`FormGroup<{ ... }>`, `NonNullableFormBuilder`). No template-driven forms for business data.
- Keep validators explicit and mirror the backend's request validation (required fields, non-negative amounts, maximum lengths) for immediate feedback only; the backend remains the authority.
- Show field errors next to their control, from both frontend validators and the backend's `ValidationProblemDetails` (`errors` keys matched to controls case-insensitively).
- Disable the submit button while a request is in flight; do not send duplicate submissions.
- After a successful change, replace the stored `rowVersion` with the one in the response.

### 7.7 RxJS patterns

- `switchMap` when a newer request replaces an older one (filters, search, route parameter changes).
- `exhaustMap` (or a disabled button) for form submissions, so a double click does not send twice.
- `forkJoin` for independent requests that must all complete.
- `catchError` in the component or service that can handle the error meaningfully; rethrow otherwise.
- Avoid duplicate API requests; share a result with `shareReplay({ bufferSize: 1, refCount: true })` only when several consumers genuinely need the same stream.

### 7.8 Interceptors and HTTP error handling

- Use functional interceptors (`HttpInterceptorFn`) registered with `provideHttpClient(withInterceptors([...]))`. No class-based interceptors.
- `interceptors/error.interceptor.ts` converts every `HttpErrorResponse` into a typed `ApiError` (`models/common/api-error.model.ts`) and rethrows it:
  - `status`, `code` (the backend's ProblemDetails `code` extension, preserved exactly, for example `ConcurrencyConflict`, `PaymentLimitExceeded`, `IdempotencyKeyReused`), `title`, `detail`, `fieldErrors` (from `ValidationProblemDetails.errors`), `traceId`, and `retryAfterSeconds` (from the `Retry-After` header on `503`).
  - Status `0` (network failure, API not running) becomes a dedicated network error.
  - A response that is not ProblemDetails still produces an `ApiError` with a generic, user-friendly message.
- The interceptor does **not** show toasts or dialogs automatically and does not swallow errors. Components decide: expected business errors (`400` field errors, `404`, `409` codes) are shown in context; `ConcurrencyConflict` prompts the user to reload the claim; `5xx` and network errors show a generic message with the `traceId`.
- No authentication or JWT interceptors: authentication is out of scope. The backend's development user needs no header; the Development-only `X-Adjuster-Id` override is not sent by the frontend unless a feature explicitly needs it.
- **Payments:** `PaymentService.recordPayment` sends an `Idempotency-Key` header. The form generates the key with `crypto.randomUUID()` once per submission and reuses it when retrying the same submission (for example after a timeout or a `503`); a new submission gets a new key.

### 7.9 Configuration and local development

- API base URL comes from `environment.apiBaseUrl` only. In development it is the relative `/api/v1`, served through the Angular dev-server proxy (`proxy.conf.json` forwarding `/api` to the API's `https://localhost:7097`, `secure: false` for the development certificate). The backend has no CORS configuration, so the proxy avoids a backend change.
- Hosting the frontend on a different origin later requires a CORS policy in the API; document it when that happens.

### 7.10 Naming conventions

- Files and folders: kebab-case with a type suffix (`claim-list-page.component.ts`, `claim.service.ts`, `claim-details.dto.ts`, `claim-status.enum.ts`, `claim-status-label.pipe.ts`, `error.interceptor.ts`).
- Classes, interfaces, types and enums: PascalCase. Enum members: PascalCase, matching the backend.
- Variables, properties, methods and functions: camelCase. Observables end in `$` only when the variable holds a stream that is not a signal.
- Constants: descriptive names (`DEFAULT_PAGE_SIZE`, not `SIZE`); module-level constants in UPPER_SNAKE_CASE.
- Component selectors: `app-` prefix, kebab-case (`app-claim-list-page`). Pipe names: camelCase (`claimStatusLabel`).

### 7.11 General coding standards

- No `any` unless explicitly justified in a comment; prefer `unknown` and narrow it.
- Prefer immutable updates (new arrays and objects, `signal.update`) over mutation; avoid unnecessary type assertions (`as`) and non-null assertions (`!`).
- Keep templates readable: no deeply nested conditions; move a non-trivial condition into a `computed` signal or a pipe.
- Use meaningful names for variables, functions and files.
- No hardcoded API URLs, no duplicate DTOs, no direct API calls from components, no business logic in templates.
- No unnecessary abstractions (no generic repository or facade layers over the entity services).
- Use reusable shared components only where there is genuine reuse.
- Keep SCSS component-scoped; global styles only for design tokens, typography and resets in `styles.scss`.
- Accessibility: semantic HTML (`main`, `nav`, `table`, `button`), a `<label>` for every form control, visible focus, full keyboard navigation, `aria-live` for asynchronous status and error messages, `aria-*` attributes only where semantics are not already provided. Do not convey status by colour alone.
- UI and UX (kept from the earlier standards): consistent spacing, typography and styling; visible loading and error states; clear feedback after success or failure; confirm irreversible actions (for example rejecting a claim or completing a payment); usable at common desktop resolutions.

### 7.12 Business rules in the frontend

- The backend enforces every business rule (section 6). The frontend may hide or disable actions that the backend would reject, to guide the user, but must still handle the backend's `400`/`409` responses.
- Offer only the actions the backend accepts: the status endpoint accepts UnderReview, PendingInformation and Rejected; approval statuses come from the approval endpoint and settlement statuses from payments.
- Never compute settlement, remaining amounts or approval status on the client; display the backend's values.

### 7.13 Frontend testing

Use the Angular CLI defaults (Karma and Jasmine) with `TestBed`; do not add a test framework without a documented reason.

- **Component unit tests:** render with `TestBed`, provide services through stubs or `HttpTestingController`, and assert on the DOM: loading, error, empty and success states; that `@for` lists render API data; that actions call the right service method.
- **Service tests:** `provideHttpClient()` and `provideHttpClientTesting()`, then `HttpTestingController` to assert the URL (built from `environment.apiBaseUrl`), method, body, query parameters and headers (for example `Idempotency-Key`), and that the typed response is returned. Call `httpTesting.verify()` after each test.
- **Interceptor tests:** flush ProblemDetails, ValidationProblemDetails, non-ProblemDetails, `503` with `Retry-After`, and status `0` responses, and assert the resulting `ApiError` (code preserved, field errors mapped, no automatic notification).
- **Form validation tests:** each validator (required, non-negative, maximum length), backend field errors mapped onto controls, and submit disabled while invalid or in flight.
- **Important user workflow tests:** component-level tests through `HttpTestingController` for list → details, a status change (success and `409 ConcurrencyConflict` reload), and a payment (success, `409 PaymentLimitExceeded`, retry reusing the same idempotency key).
- Browser end-to-end tests would need a new package (for example Playwright) and are deferred unless explicitly approved.
- Run `ng build` and `ng test --watch=false` after frontend changes, and report the actual results.

---

## 8. Security Standards

Even though authentication is excluded from the initial MVP, follow basic security practices:

- Never commit secrets, passwords, API keys, or connection strings.
- Use configuration files and environment-specific settings appropriately.
- Do not expose sensitive information in API responses.
- Validate all incoming data.
- Use parameterized SQL queries.
- Validate uploaded file type and size.
- Generate safe server-side file names for uploaded documents.
- Do not trust file extensions alone.
- Avoid storing uploaded files in publicly accessible locations.
- Do not introduce authentication or authorization unless explicitly requested for the MVP.

---

## 9. Testing Standards

Write tests for important business rules rather than focusing only on code coverage.

### Backend tests

Prioritize:
- Valid and invalid claim status transitions.
- Approval amount validation.
- Estimated liability calculations.
- Partial payment calculations.
- Completed, pending, and failed payment behavior.
- Claim settlement status updates.
- Missing claim and policy scenarios.
- Transaction failure scenarios where practical.

### Frontend tests

Prioritize:
- Claim list rendering.
- Search and filter behavior.
- Claim detail display.
- Form validation.
- Status update interactions.
- Error and loading states.

Test types, tools and conventions are defined in section 7.13.

### Validation after changes

After implementing a meaningful change:

1. Build the affected project.
2. Run relevant automated tests.
3. Verify the API behavior.
4. Check frontend integration when applicable.
5. Fix errors introduced by the change.

Never claim tests passed unless they were actually executed successfully.

---

## 10. AI Coding Assistant Instructions

These instructions are mandatory for AI coding assistants working on this repository.

### Before writing code

1. Inspect the existing solution structure.
2. Read this file and the relevant project documentation.
3. Understand the existing implementation before modifying it.
4. Identify affected projects, files, APIs, and business rules.
5. Explain the proposed approach briefly for non-trivial changes.
6. Avoid rewriting existing working code without a clear reason.

### While writing code

- Follow the architecture and coding standards in this file.
- Reuse existing implementations where appropriate.
- Do not create duplicate services, models, or utilities.
- Do not introduce unnecessary packages.
- Do not generate placeholder implementations that appear complete.
- Do not silently change API contracts.
- Do not change business rules without explaining why.
- Keep changes focused on the requested task.
- Preserve existing functionality unless explicitly instructed otherwise.

### After writing code

1. Summarize the files changed.
2. Explain important implementation decisions.
3. Build the affected projects.
4. Run relevant tests.
5. Report actual build and test results.
6. Identify any remaining issues.
7. Mention documentation that needs updating.

### Handling uncertainty

If requirements are ambiguous:

- Do not invent important business behavior.
- Identify the ambiguity.
- State the assumption being considered.
- Ask for clarification when the decision materially affects architecture or business behavior.
- For minor implementation details, use the simplest reasonable approach and document the assumption.

### AI Working Journal

Update `docs/AI-WORKING-JOURNAL.md` when a meaningful AI-assisted decision or implementation milestone occurs.

Record:
- Task and context.
- AI assistance used.
- Suggestions accepted or rejected.
- Human decisions and corrections.
- Validation performed and actual results.
- Lessons learned.

Never fabricate prompts, AI interactions, decisions, or test results.

---

## 11. Scope Control

The MVP is an adjuster-facing Claims Workbench.

In-scope priorities:
- Claims dashboard.
- Claim listing, search, filtering, and pagination.
- Claim details.
- Claim status updates.
- Financial assessment and approval.
- Payment tracking.
- Claim history.
- Basic document management.
- Basic partner repairer communication tracking.

Out of scope unless explicitly approved:
- Customer-facing claim submission.
- Authentication and authorization.
- Real payment gateway integration.
- External repairer portal.
- Real email or SMS integration.
- Fraud detection and AI-based claim assessment.
- Microservices architecture.
- Complex workflow engines.

If an in-scope requirement cannot be implemented within the assessment time limit, document it clearly as a limitation rather than pretending it is complete.

---

## 12. Definition of Done

A task is complete only when:

- The implementation meets the requested requirement.
- Existing architecture and coding standards are respected.
- Business rules are correctly enforced.
- Relevant validation and error handling are implemented.
- No unnecessary dependencies or abstractions are introduced.
- The solution builds successfully.
- Relevant tests have been executed where applicable.
- README and AI Working Journal are updated when needed.
- Known limitations are documented.

**Final principle:** Build the simplest reliable solution that demonstrates sound engineering judgment. Optimize for correctness, clarity, maintainability, and the assessment requirements—not the number of design patterns or lines of code.
