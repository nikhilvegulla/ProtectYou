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

## 7. Frontend Standards — Angular 19

### Angular architecture

- Prefer standalone components.
- Organize code by business feature rather than creating large generic folders.
- Keep components focused on presentation and user interaction.
- Move business operations and reusable logic into services.
- Use Angular dependency injection.
- Use lazy loading for feature routes where appropriate.

Suggested feature structure:

```text
src/app/
├── core/
│   ├── services/
│   ├── interceptors/
│   └── models/
├── shared/
│   ├── components/
│   ├── pipes/
│   └── directives/
├── features/
│   └── claims/
│       ├── components/
│       ├── pages/
│       ├── services/
│       └── models/
└── app.routes.ts
```

### TypeScript

- Enable and respect strict TypeScript checks.
- Avoid `any`.
- Use interfaces and types for API contracts.
- Use enums or union types for fixed business states.
- Prefer immutable updates where practical.
- Avoid unnecessary type assertions.
- Use meaningful variable and function names.

### Components and templates

- Keep templates readable.
- Avoid complex business calculations inside templates.
- Avoid excessive nested conditions.
- Use reusable components when there is genuine reuse.
- Use Angular template control flow (`@if`, `@for`, `@switch`) where appropriate.
- Track items in `@for` using stable identifiers.

### State management and RxJS

- Use RxJS for asynchronous streams and HTTP workflows.
- Unsubscribe from long-lived subscriptions using appropriate Angular lifecycle patterns.
- Prefer `switchMap` when newer requests should replace previous requests.
- Use `forkJoin` when multiple independent requests must complete together.
- Avoid nested subscriptions.
- Handle loading, error, empty, and success states.
- Do not introduce NgRx unless application complexity genuinely justifies it.

### Forms

- Prefer reactive forms for complex forms.
- Use typed reactive forms.
- Keep validation rules explicit.
- Display useful validation messages.
- Validate on both frontend and backend.
- Do not rely on frontend validation for business rule enforcement.

### HTTP and API integration

- Keep HTTP calls inside Angular services.
- Use typed request and response models.
- Avoid hardcoded API URLs throughout components.
- Configure API base URLs centrally.
- Handle API errors consistently.
- Avoid duplicate API requests where possible.

### UI and UX

- Maintain consistent spacing, typography, and component styling.
- Reuse common UI patterns.
- Ensure loading and error states are visible.
- Provide clear feedback after successful or failed operations.
- Confirm destructive or irreversible actions.
- Make the application usable at common desktop resolutions.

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
