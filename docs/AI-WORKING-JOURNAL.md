# AI Working Journal — ProtectYou Claims Workbench

This journal records how AI assistance was used while building the ProtectYou Claims Workbench: what was asked, what the AI produced, what was accepted, rejected or changed, and how the results were checked.

Only real interactions and verified outcomes are recorded. The summary and sections 1–6 read in about ten minutes; the full log of every task and every test run is in the appendices.

## Contents

- [Collaboration Summary](#collaboration-summary)
- [1. Assessment Overview](#1-assessment-overview) · [2. Problem Decomposition Approach](#2-problem-decomposition-approach) · [3. Initial Technology Decisions](#3-initial-technology-decisions) · [4. Architecture Decisions](#4-architecture-decisions)
- [5. AI Suggestions Rejected or Modified](#5-ai-suggestions-rejected-or-modified)
- [6. Final Reflection](#6-final-reflection)
- [Appendix A: Detailed Interaction Log](#appendix-a-detailed-interaction-log) (every task, oldest first)
- [Appendix B: Implementation Validation and Testing](#appendix-b-implementation-validation-and-testing) (commands and exact results)

## Collaboration Summary

### a) Tools

- **Grok Build**: AI coding agent working in the repository. The log records it for the 2026-12-12 work.
- **Claude Code** (VS Code extension): AI coding agent working in the repository from the 2026-12-13 repository review onwards.
- **`.cursor/` rules and skill**: my engineering standards saved as a skill (`.cursor/skills/protectyou-engineering-standards/SKILL.md`), and an always-applied rule (`.cursor/rules/engineering-standards.mdc`) that makes the agent load them for every change and holds my review workflow.
- **Claude (claude.ai)**: used on 2026-12-13 for independent reviews of the repo against the assessment brief, rubric scoring, a review of this journal, and writing prompts for the coding agent.

### b) How I worked

I set the standards first ([Engineering standards adopted](#2026-12-12--engineering-standards-adopted)). Then, for each task: the AI inspected the code and proposed a plan; I added required changes or chose between its options; it built and ran the tests and reported exact counts; I reviewed; I committed. On 2026-12-12 I set two standing instructions ([README aligned with the standards; review workflow agreed](#2026-12-12--readme-aligned-with-the-standards-review-workflow-agreed)):

> 1. Update the README and related documents, including this journal, with every change.
> 2. Do not commit until the user has reviewed the changes.

I did not always keep to my own loop. I committed the AutoMapper change (`12e47c2`) before any build had run. I committed Milestones 2 and 3 and their follow-ups as the batch of 27 commits made at 11:54–11:55 on 2026-12-13, so the history does not show the order the work was built in.

### c) Where I directed the AI

- **Claims list plan.** I approved it only with required changes: `long` OFFSET arithmetic tested with `int.MaxValue`, literal LIKE escaping for `%`, `_`, `[` and `\`, a fixed sort, and `adjusterId` documented as a filter, not authorization. The `int.MaxValue` page returns an empty page with correct totals from real SQL Server ([Milestone 1: Claims Listing API (GET /api/v1/claims)](#2026-12-12--milestone-1-claims-listing-api-get-apiv1claims)).
- **"RowVersion alone is not sufficient."** I asked for locking so two simultaneous payments cannot both pass the limit check. The AI locks the claim row (`UPDLOCK`) first, and a test shows a second payment waits and then fails against the new total ([Milestone 3: Financial assessment, approval, payments and history](#2026-12-13--milestone-3-financial-assessment-approval-payments-and-history)).
- **Status endpoint bypass.** I noticed `POST …/status` could set Approved or Settled directly and skip the approval and payment workflows. It now accepts only the manual moves; the change is recorded as breaking ([Status endpoint restricted to manual workflow transitions](#2026-12-13--status-endpoint-restricted-to-manual-workflow-transitions)).
- **Nine requests per page load.** I saw them in the Network tab and asked why. The first caseload asked for one count per status; one `status-counts` endpoint brought a page load down to two requests ([One status-counts request instead of eight](#2026-12-13--one-status-counts-request-instead-of-eight)).
- **Empty columns and wrong currency.** When they were still missing after the AI's fixes, I asked it to inspect the live response before changing more UI. That found my API was running an old build; there was no code defect ([Investigation: names and currency still missing in the caseload](#2026-12-13--investigation-names-and-currency-still-missing-in-the-caseload)).
- **Current user.** I asked whether the logged-in user could live in something like a static `AppContext`. The AI argued against it: a static is shared across concurrent requests, cannot be swapped in tests and breaks my standards' no-global-state rule, and `AppContext` clashes with `System.AppContext`. I agreed to a scoped `IUserContext` with a configured development user ([Current user as IUserContext; test fakes removed](#2026-12-13--current-user-as-iusercontext-test-fakes-removed)).
- **Development database.** The AI recommended LocalDB to match the README for reviewers. I chose `localhost`, because that is where my database is ([Development connection string moved to localhost](#2026-12-13--development-connection-string-moved-to-localhost)).

### d) Where I overrode the AI, and what it cost

- **Throwaway test database.** On 2026-12-12 I declined it and chose not to touch any database. As a result, commit and rollback were proven only with fake ADO.NET objects. Later that evening the database-tables task added 30 SQL Server integration tests on a throwaway LocalDB database, and I accepted them when I committed `9d01077`. On 2026-12-13 I chose to run the list API tests that way too. So I changed my mind: the approach I first declined became how every integration and API test runs. The log does not record why.
- **"Fewer tests, manual LocalDB."** I had the AI delete its in-memory fakes and the service and API tests built on them. The coverage lost: the list API's cancellation-token and "repository not called on a 400" checks; the `AddApplication_ResolvesClaimService…` test; every automated API-level check of the details and status endpoints; any test of `DevelopmentUserContext`. Later entries added API tests for the status endpoint and for error shapes, but the README still lists the details endpoint and `DevelopmentUserContext` as without API-level tests.
- **Skipped checks.** On 2026-12-12 I skipped watching `/health` fail, so its `503` response has still never been observed. I skipped the test-package upgrade, so the test projects still use xUnit 2.5.3 and Test SDK 17.8.0, which pulled in two High advisories in test-only packages; the vulnerability check has not been run again. I also told the AI not to stop the API it had started, so later builds had to go to a separate folder because the files were locked.
- **Adjuster filter.** I rejected a new adjusters endpoint and deferred the filter. The README ranks "no authentication or per-adjuster caseload" as the top known gap.

### e) Where the AI was wrong

| Date | What the AI got wrong | Caught by | Impact | Link |
|---|---|---|---|---|
| 2026-12-12 | Stopped the wrong process, so `/health` ran a query against LocalDB against my instruction, then misread the response | The AI itself (startup log) | One read-only `SELECT 1` | [Section 5](#caught-by-tests-or-by-the-ais-own-checks) |
| 2026-12-12 | Delivered the AutoMapper change without a build and stated the wrong `IMapper` lifetime | Tests (next task's build) | I committed a test project that did not compile (`12e47c2`) | [Database models and AutoMapper](#2026-12-12--database-models-and-automapper) |
| 2026-12-12 | `[Produces("application/json")]` replaced `application/problem+json` on `400` responses | Tests (11 API tests) | Fixed before commit | [Milestone 1: Claims Listing API (GET /api/v1/claims)](#2026-12-12--milestone-1-claims-listing-api-get-apiv1claims) |
| 2026-12-12 | List order relied on `CreatedOn` alone, which two claims can share | Tests (one failed run) | `ClaimNumber` added as a tie-breaker | [Database tables, entities and Dapper repositories](#2026-12-12--database-tables-entities-and-dapper-repositories) |
| 2026-12-13 | Advised "restart the API" without saying it must also be rebuilt | Me (the columns were still empty), then the AI's investigation | A second round of UI changes for a problem that was not in the code | [Investigation: names and currency still missing in the caseload](#2026-12-13--investigation-names-and-currency-still-missing-in-the-caseload) |
| 2026-12-13 | Caseload table wider than its panel; then fixed widths that clipped the View column | The AI itself (screenshots) | Fixed before commit | [Claims caseload (first frontend feature)](#2026-12-13--claims-caseload-first-frontend-feature), [Caseload review fixes and refinements](#2026-12-13--caseload-review-fixes-and-refinements) |
| 2026-12-13 | Empty cell in the financial grid; unstyled radio buttons; misaligned action cells | The AI itself (screenshots) | Fixed before commit | [Claim details page (second frontend feature)](#2026-12-13--claim-details-page-second-frontend-feature), [Payments on claim details (record payment, payment status)](#2026-12-13--payments-on-claim-details-record-payment-payment-status) |
| 2026-12-13 | Approval buttons touching; dialog hint running into its label | Me (screenshots) | Fixed in one shared rule | [Claim details refinements: alignment, payment form defaults, newest-first history](#2026-12-13--claim-details-refinements-alignment-payment-form-defaults-newest-first-history) |
| 2026-12-13 | Faults in its own frontend tests: a timing-sensitive dialog test, totals read as joined text, an edit script that failed silently on `€` | Tests and the AI's repeated runs | Fixed before commit | [Claim details workflow actions (status, assessment, approval)](#2026-12-13--claim-details-workflow-actions-status-assessment-approval), [Payments on claim details (record payment, payment status)](#2026-12-13--payments-on-claim-details-record-payment-payment-status) |
| 2026-12-13 | Component stylesheets over the 4 kB budget | Tests (`ng build` warning) | Duplicates merged or components split | [Claim details page (second frontend feature)](#2026-12-13--claim-details-page-second-frontend-feature) |
| 2026-12-13 | The file-upload error key was `File` or `file` depending on binding | Tests (first API run) | Key fixed to `file` | [Document management (basic), end to end](#2026-12-13--document-management-basic-end-to-end) |
| 2026-12-12 to 2026-12-13 | Journal and README statements went out of date (three found in the repo review; "Planned", "not built" and the like later) | The AI's repo review; later an independent review against the rubric | Two clean-up passes | [Repository review against the assessment brief](#2026-12-13--repository-review-against-the-assessment-brief), [Rubric gap fixes, Phase 1: documentation accuracy](#2026-12-13--rubric-gap-fixes-phase-1-documentation-accuracy) |
| 2026-12-13 | The Docker setup was written but never run (Docker is not installed here) | The AI itself (said so in the README) | The macOS and Linux path is unverified | [Rubric gap fixes, Phase 4: repo hygiene and running on any machine](#2026-12-13--rubric-gap-fixes-phase-4-repo-hygiene-and-running-on-any-machine) |

---

## 1. Assessment Overview

Build a fullstack **Claims Workbench** for ProtectYou Insurance, which processes motor and property claims across six markets. Adjusters currently rely on legacy screens, spreadsheets and email.

Core capabilities requested:

- Caseload management (view and filter assigned claims)
- Claim detail and history
- Status transitions
- Document attachment
- Repairer communication

Constraints: C#/.NET or Java/Spring Boot backend; justified frontend and database choices; must run locally; no deployment pipeline required.

The brief is deliberately underspecified. Decomposition, service boundaries, data model and prioritization are part of the assessment.

## 2. Problem Decomposition Approach

1. **Fix the stack and constraints first.** Backend, frontend and database choices, with justifications, before writing code.
2. **Set up a layered solution skeleton.** Agree project boundaries and dependency direction before any feature code, so features land in the right place.
3. **Model the domain.** Entities, enums and the claim status state machine in `ProtectYou.Core`.
4. **Define the database schema** for SQL Server.
5. **Build features as vertical slices** in priority order: caseload, then claim detail, then status transitions, then documents, then messaging. Each slice goes through repository, service, controller and UI.
6. **Validate each slice** with a build and tests before moving on.

Current position (2026-12-14): steps 1–4 are complete. Slices built end to end (API and Angular UI): the caseload (list, status counts and outstanding exposure per currency), claim details, status transitions, financial assessment and approval, payments (record, complete or fail) with history, and documents (upload, list, download). Not built: repairer communication, authentication and per-adjuster caseloads, markets and claim type. On 2026-12-14 the claims controller was split into claims, payments and documents controllers, the Application helpers and service interfaces were moved out of `Services/`, and a schema reference with an ER diagram was added (`docs/database-schema.md`).

## 3. Initial Technology Decisions

| Area | Decision | Rationale (summary) |
|---|---|---|
| Backend | ASP.NET Core, .NET 8 | Allowed by the brief; strong fit for a transactional, relational domain. `net8.0` was already the target of the initial Visual Studio project and was kept. |
| Data access | Dapper + Microsoft.Data.SqlClient | Explicit, reviewable SQL for a filter-heavy caseload. No migrations; schema is hand-written. |
| Database | SQL Server | Relational integrity, transactions, `rowversion` concurrency. LocalDB was the first plan; development now uses a default instance on `localhost`, the automated tests use throwaway LocalDB databases, and `docker-compose.yml` adds a container for macOS and Linux (not yet run). |
| Frontend | Angular 19 | Opinionated structure for a form-heavy, route-heavy internal tool. Version set by the engineering standards. Built in `src/ProtectYou.Web/`. |
| API docs | Swashbuckle (Swagger) | Already used by the initial project; OpenAPI output can drive a generated Angular client. |

**Change from the earlier plan:** the first README draft named EF Core for data access and used the project names `ProtectYou.Api` and `ProtectYou.Domain`. The solution setup specified Dapper and the names `ProtectYou.API` and `ProtectYou.Core`, and the README was updated to match.

## 4. Architecture Decisions

- **Lightweight Clean Architecture in a modular monolith.** Four projects: `ProtectYou.API`, `ProtectYou.Application`, `ProtectYou.Core`, `ProtectYou.Infrastructure`.
- **Dependency direction:** API → Application, API → Infrastructure, Application → Core, Infrastructure → Application, Infrastructure → Core. Core has no dependencies.
- **Repository interfaces live in Application** and are implemented in Infrastructure, so Application has no dependency on Dapper or SQL Server.
- **No CQRS or MediatR.** These were explicitly excluded to keep the setup minimal. AutoMapper was excluded at first too, then adopted for database-model mapping (see "Database models and AutoMapper"). Application services map to response DTOs by hand.
- **Projects live under `src/`**, with the solution file at the repository root.
- **Multi-market:** the intended design is a single schema with a `MarketId` discriminator rather than schema-per-market. Not built; see the README's Known gaps.
- **Data access via a scoped `ProtectYouDbContext`** (introduced as `DbSession`, renamed and refactored on 2026-12-12): one connection and at most one transaction per request scope, shared by all repositories and the Unit of Work. Transaction logic (begin, commit, rollback) lives only in the context. `UnitOfWork` is the Application-facing interface that delegates to it. The connection factory is a singleton that only creates new, unopened connections. There is no `SaveChanges()`-style API, because Dapper does no change tracking.

---

## 5. AI Suggestions Rejected or Modified

This section keeps everything the earlier version of this list recorded, rewritten in my voice and sorted by who caught or changed it.

### Caught or changed by me

- **Claims Listing API plan (2026-12-12).** I approved the AI's plan only with required changes, and all were implemented: `long` OFFSET arithmetic with an `int.MaxValue` page-number test; `AdjusterId` documented as a development filter, not authorization; literal LIKE escaping checked for `%`, `_`, `[` and `\`; the fixed sort `CreatedOn DESC, ClaimNumber DESC`; the existing unbounded list methods left alone; cancellation tokens passed through every layer ([Milestone 1: Claims Listing API (GET /api/v1/claims)](#2026-12-12--milestone-1-claims-listing-api-get-apiv1claims)).
- **Milestone 2 brief (2026-12-13).** My brief had three problems, which the AI found and put to me:
  - It referred to an "existing development identity stub", but none existed. The AI asked instead of inventing one; I chose the `X-Adjuster-Id` header design. I later changed it to a configured development user with the header as a Development-only override ([Current user as IUserContext; test fakes removed](#2026-12-13--current-user-as-iusercontext-test-fakes-removed)).
  - Its matrix-only rule would have let a status contradict the amounts in my standards. I chose to add amount requirements.
  - Its request had a `reason` with nowhere to store it. The AI added `ClaimHistory.Reason` (script 007) without asking separately. I reviewed it when the batch was committed; script 007 is commit `1822017`.
- **Status endpoint bypass (2026-12-13).** I saw that `POST …/status` could set the approval and settlement statuses directly. I had it restricted to the manual moves, so those statuses come only from the approval and payment endpoints ([Status endpoint restricted to manual workflow transitions](#2026-12-13--status-endpoint-restricted-to-manual-workflow-transitions)).
- **Payment concurrency (2026-12-13).** I told the AI that "RowVersion alone is not sufficient" for the cumulative payment limit and asked for a locking strategy ([Milestone 3: Financial assessment, approval, payments and history](#2026-12-13--milestone-3-financial-assessment-approval-payments-and-history)).
- **Nine requests for one page (2026-12-13).** I saw nine `claims` calls in the Network tab for one caseload load; the fix was one status-counts endpoint ([One status-counts request instead of eight](#2026-12-13--one-status-counts-request-instead-of-eight)).
- **Empty columns and wrong currency (2026-12-13).** I reported them twice, and the second time asked for the live response to be checked before any more UI changes ([Investigation: names and currency still missing in the caseload](#2026-12-13--investigation-names-and-currency-still-missing-in-the-caseload)).
- **Spacing defects (2026-12-13).** I sent screenshots of touching approval buttons and a hint running into a label; the AI fixed them in one shared rule ([Claim details refinements: alignment, payment form defaults, newest-first history](#2026-12-13--claim-details-refinements-alignment-payment-form-defaults-newest-first-history)).
- **Repeated test runs (2026-12-13).** I stopped a loop of integration runs the AI started to capture an intermittent failure. It then found the cause by reading the code ([Payment status lifecycle](#2026-12-13--payment-status-lifecycle)).

### Caught by tests or by the AI's own checks

- **Microsoft.Data.SqlClient version (2026-12-12).** `dotnet add package` without a version installed 8.0.0. On `net8.0`, 8.0.0 pulls in .NET 10 runtime packages (for example System.Text.Json 10.0.15 and Microsoft.Extensions.* 10.0.15). The AI compared the nuspec dependency groups of 6.1.x, 7.1.2 and 8.0.0 and pinned 7.1.2, the newest release whose `net8.0` dependencies are all 8.x. It also avoids the Azure.Identity chain in 6.1.x.
- **README terminal statuses (2026-12-12).** The first README, carried over from my planning notes, said "Closure and cancellation are statuses". My standards have no Closed or Cancelled status; Rejected and Settled are terminal. The AI corrected the README and removed the assumption "status transitions are constrained", because the transitions are now specified.
- **Unintended database query (2026-12-12).** When restarting the API to test `/health` against `localhost`, the AI stopped only the PowerShell wrapper of the earlier instance, so its `dotnet` process kept port 5299. The new instance could not bind, and `/health` was answered by the old instance, which ran `SELECT 1;` against LocalDB against my "don't touch any database" choice. The query was read-only. The AI first misread the Healthy response, then found the cause in the startup log ("address already in use"). Its lesson: confirm which process owns the port, and stop the real `dotnet` process, before reusing it.
- **AutoMapper change without a build (2026-12-12).** The task ended without a build or test run, and its journal entry and the README said `IMapper` was a singleton. I committed it as `12e47c2`. The next task's build showed the test project did not compile (AutoMapper 15 constructor change), 9 DI tests failed (no `ILoggerFactory` in a bare `ServiceCollection`) and one test asserted the wrong lifetime (AutoMapper registers `IMapper` as transient). Fixed in the Claims Listing API task. Its lesson: never describe library behaviour, such as service lifetimes, without a test run, and say clearly when a change has not been built.
- **`[Produces("application/json")]` (2026-12-12).** It overrode the `application/problem+json` type of `400` responses. The API tests caught it (11 failures) and the attribute was removed.
- **Later items** are in the table in [Where the AI was wrong](#e-where-the-ai-was-wrong).

### AI recommendations I declined

- **Throwaway integration-test database (2026-12-12).** The AI recommended tests that create a temporary database to prove commit and rollback against real SQL Server. I chose not to touch any database, so commit and rollback were proven only with fake ADO.NET objects. I changed my mind later the same evening: see [Where I overrode the AI](#d-where-i-overrode-the-ai-and-what-it-cost).
- **Running the schema scripts against `ProtectYou` (2026-12-12).** I skipped it, so the scripts were run only against throwaway test databases at that point.
- **Further runtime checks (2026-12-12).** I skipped three steps: calling `/health` with the default `localhost` configuration to see the failure response; stopping the API process the AI had started; and upgrading the test project's packages to clear a vulnerability advisory (see Appendix B).
- **Fewer tests (2026-12-13).** The AI had built in-memory fakes for service and API tests. I chose "Fewer tests, manual LocalDB" ([Current user as IUserContext; test fakes removed](#2026-12-13--current-user-as-iusercontext-test-fakes-removed)).
- **`GET /api/v1/adjusters` (2026-12-13).** The AI recommended it for the caseload's adjuster filter. I rejected it and deferred the filter ([Claims caseload (first frontend feature)](#2026-12-13--claims-caseload-first-frontend-feature)).
- **LocalDB for development (2026-12-13).** The AI recommended LocalDB to match the README for reviewers; I chose `localhost`, where my database is ([Development connection string moved to localhost](#2026-12-13--development-connection-string-moved-to-localhost)).
- **Proposals with no decision recorded:** a `CHECK` constraint on `Policy.CurrencyCode` ([Investigation: names and currency still missing in the caseload](#2026-12-13--investigation-names-and-currency-still-missing-in-the-caseload)) and an increasing tie-break column for history order ([Payment status lifecycle](#2026-12-13--payment-status-lifecycle)). Neither has been built.

---

## 6. Final Reflection

**Pace.** The commits run from 2026-12-12 19:01 to the morning of 2026-12-14, with final refactors and documentation on 2026-12-14. That is far more than the brief's 2–3 hour target and its 5 hour cap. I can't say exactly how many hours I worked from the history: 27 of my commits carry the times 11:54–11:55 on 2026-12-13, because I committed that work in one batch.

AI sped up the parts that are large but well defined. It scaffolded the four-project solution and the Angular 19 app. It wrote tests in volume: every status pair, the payment limits, concurrency races, and SQL Server tests on throwaway databases. The last full run was 577 backend tests and 154 frontend tests. It wrote and updated the README, the ADRs and this log. It ran investigations I would have done slower by hand, such as tracing the empty caseload columns to a stale build and the intermittent history test to equal timestamps.

Three things slowed me down. The stale-build problem took two rounds: first UI changes, then the investigation that showed my API had never been rebuilt. The history-order test failed now and then from the payment work onwards. I stopped one loop of runs, and the fix, a schema change, is still not made. The documentation grew longer than a reviewer needs: the README needed a one-screen summary on top, and this journal needed this restructure.

**Quality.** I trust the code that real SQL Server tests cover most. The payment lock test holds the claim's update lock on another connection and shows a second payment waits, then fails against the new total. The idempotency tests race five requests with one key and get one payment. The snapshot test for claim details was shown to fail when the read went back to READ COMMITTED. I trust least what has no API-level test: the claim details endpoint as a whole and `DevelopmentUserContext`. The `/health` failure response and deadlock handling have never been observed, the 11 MB upload limit has no test, the Docker path has never run, and there are no browser end-to-end tests.

**Where the AI needed correcting.** Tests caught most of its code mistakes: the AutoMapper break, the `[Produces]` attribute, the ordering tie, the upload error key. Its own screenshots caught most layout faults. I caught what needed someone looking at the running app or the design: the empty columns, the nine requests, the spacing, and the status endpoint that could bypass the workflows. Out-of-date documentation was caught by reviews, first the AI's own, then an independent one against the rubric.

**What I would do differently.** I would keep the rules the AI wrote down after its mistakes: check which process owns a port before reusing it, and never trust a claim about a library without a test run. I would not commit anything that has not been built, as I did with `12e47c2`. I would commit in small steps as the work lands, not in one batch at the end. And I would fit the scope to the time limit: the commits span about a day against a 5 hour cap, and authentication, repairer communication and markets are still not built.

The Collaboration Summary and this reflection were drafted with AI assistance from this log and the git history, then reviewed and edited by me.

---

## Appendix A: Detailed Interaction Log

Every task, oldest first, as recorded at the time (in the third person). Each starts with a one-line summary. Outcomes were updated afterwards with the commit that holds the work.

### 2026-12-12 — Solution and project setup

*In one line: The AI created the four .NET 8 projects and their references; I accepted it.*

**Prompt (summary):** Create four projects (API, Application, Core, Infrastructure) in the existing `ProtectYou` solution with specified responsibilities, references, folders and packages (Dapper, Microsoft.Data.SqlClient, Swashbuckle). Keep the existing target framework, preserve existing files, and add no sample code or extra frameworks. Restore and build.

**What the AI found:**

- The existing solution contained one project, `ProtectYou.csproj`, a Visual Studio Web API template (WeatherForecast sample, Swashbuckle 6.6.2, Dockerfile) targeting `net8.0`.
- Installed SDKs were 6.0.428 and 9.0.301, with no .NET 8 SDK and no `global.json`. Builds use SDK 9.0.301 to target `net8.0`.

**What the AI did:**

- Created the four projects under `src/`, all targeting `net8.0` with nullable reference types enabled.
- Placed them outside the template project's folder, because SDK-style projects automatically compile every `.cs` file under their directory.
- Removed generated template samples from the new projects (`WeatherForecast*`, `Class1.cs`).
- Created the requested folders, each with a `.gitkeep`.
- Added the project references and installed Dapper 2.1.100 and Microsoft.Data.SqlClient into Infrastructure. Swashbuckle 6.6.2 came from the Web API template and matches the original project.

**Outcome:** accepted.

### 2026-12-12 — Solution cleanup

*In one line: I chose to drop the template project from the solution but keep its files, and to move the solution to the root.*

**Prompt (summary):** The AI recommended removing the original template project from the solution and moving the solution file to the root. The user chose to remove the template project from the solution while keeping its files on disk, and to move `ProtectYou.sln` to the repository root.

**What the AI did:** removed `ProtectYou.csproj` from the solution, moved `ProtectYou.sln` to the root, rewrote the project paths inside it, and rebuilt.

**Outcome:** accepted.

### 2026-12-12 — Documentation setup

*In one line: The AI wrote the first README and this journal.*

**Prompt (summary):** Create an initial `README.md` and this journal, then commit both.

**What the AI did:** rewrote the existing README to reflect the actual solution (Dapper, real project names, current layout) while keeping the earlier planning content (Angular, LocalDB, multi-market model, API contract, assumptions). Every unimplemented feature is marked as planned. Created this journal and initialized the git repository to commit the documentation.

**Outcome:** Accepted; committed in `eddb68c`.

### 2026-12-12 — Engineering standards adopted

*In one line: I gave the AI my engineering standards; it saved them as a Cursor skill plus an always-applied rule.*

**Prompt (summary):** The user provided a full engineering standards document (architecture, C#/API, SQL Server/Dapper, claim business rules, Angular 19, security, testing, AI assistant instructions, scope, definition of done). The user asked for it to be saved as a skill and followed for every change.

**What the AI did:**

- Saved the document verbatim as a project skill: `.cursor/skills/protectyou-engineering-standards/SKILL.md`.
- Added an always-applied project rule, `.cursor/rules/engineering-standards.mdc`, that points to the skill. A skill is only loaded when the agent judges it relevant; the rule makes the standards apply to every change.

**Human decisions recorded in the standards:** the claim status lifecycle and allowed transitions, the financial and approval rules, and the MVP scope (which adds a dashboard, financial assessment and approval, and payment tracking).

**Outcome:** accepted.

### 2026-12-12 — README aligned with the standards; review workflow agreed

*In one line: I set my two standing instructions: keep the docs updated with every change, and no commit before my review.*

**Context:** After adopting the standards, the AI pointed out where the README conflicted with them. The user asked for the README to be updated, and set two standing instructions:

1. Update the README and related documents, including this journal, with every change.
2. Do not commit until the user has reviewed the changes.

**What the AI did:**

- Updated `README.md`:
  - The frontend is now Angular 19.
  - The planned module list now matches the in-scope priorities in the standards.
  - New Business Rules section: claim lifecycle, financial amounts and rules, approval status, audit history.
  - New Scope section with the out-of-scope list from the standards.
  - Added the `Payment` entity and renamed `ClaimStatusHistory` to `ClaimHistory`.
  - Repairer communication is now basic communication tracking, not message threads.
  - Added the planned database type conventions and HTTP status code conventions.
  - Linked the README to the standards.
- Payments, financial assessment, history and repairer communication endpoints are listed as still to be defined; no endpoint paths were invented.
- Added a "Review workflow" section to `.cursor/rules/engineering-standards.mdc` with both instructions, so they apply in future sessions.
- Left all changes uncommitted for review.

**Outcome:** accepted. The user reviewed and committed the changes (`34474e4`).

### 2026-12-12 — SQL Server, Dapper, Repository and Unit of Work setup

*In one line: Data-access foundation; I declined the AI's throwaway test database and chose not to touch any database.*

**Prompt (summary):** Configure SQL Server connectivity with Dapper. Store `Server=localhost;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;` in `appsettings.json` and support environment-specific overrides. Add `IDbConnectionFactory`, repository interfaces and implementations, and `IUnitOfWork`/`UnitOfWork` with async begin, commit and rollback that share one connection and transaction. Register everything via `AddInfrastructure(configuration)`, add a `SELECT 1;` connectivity endpoint, and demonstrate a claim update plus history insert in one transaction. Do not implement full CRUD.

**What the AI found before coding:**

- There is no SQL Server Database Engine service on this machine; `sqlcmd -S localhost` failed. LocalDB (`MSSQLLocalDB`, SQL Server 2019 Express) works and already has an empty `ProtectYou` database.
- The standards say "never commit connection strings", but the requested string uses Windows authentication and contains no credentials.

**Human decisions (asked via a multiple-choice question):**

1. Connection string: keep the `localhost` string in `appsettings.json` as requested, and override it with LocalDB in `appsettings.Development.json`.
2. Database use: **don't touch any database**; build and run tests without a database. The AI's recommendation, a throwaway integration-test database, was declined.

**What the AI did:**

- **Core:**
  - `ClaimStatus` enum, with the eight statuses from the standards.
  - Minimal `ClaimHistory` entity, with the fields listed in the standards.
  - `ClaimHistoryActions.StatusChanged` constant.
- **Application:** `IUnitOfWork`, `IClaimRepository` (`GetStatusAsync`, `UpdateStatusAsync`) and `IClaimHistoryRepository` (`AddAsync`).
- **Infrastructure:**
  - `IDbConnectionFactory` and `SqlConnectionFactory`, registered as a singleton. They create a new, unopened connection per call.
  - A scoped `DbSession` holding the request's connection and transaction.
  - `ClaimRepository` and `ClaimHistoryRepository`, using async Dapper, `CommandDefinition` with the session transaction, `DynamicParameters`, explicit columns, and `DbType.DateTime2` for timestamps.
  - `UnitOfWork`, which throws on begin-while-active and on commit or rollback without an active transaction, and always disposes and clears the transaction.
  - `DatabaseHealthCheck`, which runs `SELECT 1;` on its own connection and returns a fixed failure description.
  - `AddInfrastructure(configuration)`, which fails fast if `ConnectionStrings:DefaultConnection` is missing.
- **API:** `AddApplicationHealthChecks()` and `MapApplicationHealthChecks()`, which serve `GET /health` with a JSON body (200 or 503). Also updated `Program.cs`, both appsettings files and the `.http` file.
- **Packages (Infrastructure):**
  - Microsoft.Extensions.Configuration.Abstractions 8.0.0, needed for `AddInfrastructure(IConfiguration)`.
  - Microsoft.Extensions.DependencyInjection.Abstractions 8.0.2, needed for `IServiceCollection` (same version SqlClient already brings in).
  - Microsoft.Extensions.Diagnostics.HealthChecks.Abstractions 8.0.34, needed for `IHealthCheck`.
  - No EF Core, MediatR or other frameworks.
- **Tests:** new `tests/ProtectYou.Infrastructure.Tests` project (xUnit, template versions; `coverlet.collector` removed; Microsoft.Extensions.DependencyInjection 8.0.1 and Configuration 8.0.0 added for registration tests). Fake ADO.NET objects record the SQL text, parameters, connection and transaction of every command Dapper executes.
- **Demonstration:** the update-claim-then-insert-history transaction is demonstrated in the unit tests (`UpdateStatusWithHistoryAsync`) rather than in an application service. A service would have needed the status transition rules, which is the claim status feature itself and was explicitly out of scope.

**Assumptions made (minor, documented in the README):** `int` claim IDs; status stored as its text name; provisional table and column names (`dbo.Claims.ClaimId`, `dbo.Claims.Status`, `dbo.ClaimHistory.*`); UTC timestamps.

**Outcome:** Accepted after changes. Before I reviewed it, the next entry refactored it and the one after removed its repositories ([Repositories and models removed](#2026-12-12--repositories-and-models-removed)). The result was committed in `5c905db`.

### 2026-12-12 — Refactor into a DbContext-style `ProtectYouDbContext`

*In one line: I asked for one scoped context owning the connection and transaction; the AI explained its plan first.*

**Prompt (summary):** Replace the connection and transaction handling with a lightweight `ProtectYouDbContext` in `Infrastructure/Data/`. It should own one lazily opened connection per scope and the transaction lifecycle, implement `IDisposable` and `IAsyncDisposable`, prevent use after disposal, and handle connection states safely. Refactor `UnitOfWork` to use it without duplicating logic, keep the connection factory, and register both as scoped. **Do not create or expand repositories**; only make compatibility changes. Explain the plan before editing.

**Plan given to the user before editing:** rename `DbSession` to `ProtectYouDbContext` and move transaction logic into it from `UnitOfWork`. Make `UnitOfWork` delegate. Leave `IUnitOfWork`, the connection factory and the health check unchanged. Change repositories only in their constructor type.

**What the AI did:**

- **Created `ProtectYouDbContext`** (replacing `DbSession.cs`):
  - Lazy connection.
  - `BeginTransactionAsync`, `CommitTransactionAsync`, `RollbackTransactionAsync`, plus `HasActiveTransaction` and a read-only `Transaction` (previously publicly gettable, internally settable).
  - Nested transactions rejected.
  - Commit or rollback always ends and disposes the transaction, even on failure.
  - `ObjectDisposedException` on every operation after disposal.
- **Behaviour change (safety fix):** previously, if the connection broke during a transaction, the session closed and reopened it, so later commands would run outside the transaction. The context now throws `InvalidOperationException` in that case. With no transaction active, it still reopens.
- **`UnitOfWork`** now holds only the context and the repositories, and delegates the transaction methods. `IUnitOfWork` is unchanged.
- **Repositories:** compatibility-only change in `ClaimRepository` and `ClaimHistoryRepository`. The constructor parameter changed from `DbSession` to `ProtectYouDbContext` and the field was renamed from `_session` to `_dbContext`. SQL and methods are unchanged.
- **DI:** `AddScoped<ProtectYouDbContext>()` replaces `AddScoped<DbSession>()`. Other registrations are unchanged.
- **Tests:**
  - New `ProtectYouDbContextTests` (16 tests).
  - `UnitOfWorkTests` updated for the new type; its disposal test moved to the context tests.
  - Registration tests updated, plus a new scope-level test.
  - The fakes gained `FailOnCommit` and `SimulateConnectionLoss()`.

**Design trade-offs noted:**

- `UnitOfWork` is now a thin delegating class. It is kept because Application cannot reference Infrastructure, so it is the only way application services can control transactions, and it groups the repositories.
- Repositories can technically call `BeginTransactionAsync` on the context directly. By convention only the Unit of Work does; no extra interface was added to enforce this.

**Outcome:** accepted. Committed by the user's request together with the next entry (`5c905db`).

### 2026-12-12 — Repositories and models removed

*In one line: I asked for the early repositories to be removed; the AI noted this lost the proof that commands use the transaction.*

**Prompt:** "remove the repositories and other added models, interfaces".

**Interpretation:** remove the repositories, their interfaces, and the Core models that existed only for them. Keep `IUnitOfWork` and the infrastructure that earlier tasks explicitly required (`ProtectYouDbContext`, the connection factory and the health check).

**What the AI did:**

- **Deleted:**
  - Repositories: `ClaimRepository`, `ClaimHistoryRepository`.
  - Interfaces: `IClaimRepository`, `IClaimHistoryRepository`.
  - Core models: `ClaimHistory` entity, `ClaimStatus` enum, `ClaimHistoryActions` constants.
- Restored `.gitkeep` in the now-empty `Repositories`, `Entities`, `Enums` and `Constants` folders.
- `IUnitOfWork` and `UnitOfWork` no longer expose `Claims` or `ClaimHistory`; they keep only the transaction members. `UnitOfWork` now takes only `ProtectYouDbContext`.
- `AddInfrastructure` no longer registers repositories.
- **Tests:**
  - Removed the repository tests and the claim-update-with-history transaction demonstration, since they depended on the deleted repositories.
  - Trimmed the fakes to connections and transactions only (removed the command, parameter and recording fakes).
  - Updated the registration tests.
- The README no longer lists the provisional `dbo.Claims` and `dbo.ClaimHistory` columns, or the `int` ID, text status and UTC assumptions, because nothing in the code depends on them now.

**Consequence:** there is no longer any proof that Dapper commands pick up the context's transaction. That needs re-testing when repositories are added.

**Outcome:** accepted. The user reviewed and asked for a commit: `5c905db` "Add Dapper data access foundation with DbContext and Unit of Work".

### 2026-12-12 — Database tables, entities and Dapper repositories

*In one line: The six tables, entities and repositories, with the first SQL Server integration tests on a throwaway database.*

**Prompt (summary):** a detailed task to implement exactly six tables (`User`, `Policy`, `Claim`, `ClaimHistory`, `ClaimPayment`, `Document`), with the column list, types and amount constraints given per table, plus Core entities and enums, repository interfaces in `Application/Interfaces/Repositories`, Dapper implementations, Unit of Work integration, DI, and validation against the `ProtectYou` database. No controllers, services, ClaimCommunication or extra tables.

**What the AI did:**

- **SQL scripts (`database/001`–`006`):**
  - One re-runnable script per table, in the given creation order.
  - All constraints are explicitly named.
  - The specified amount and date checks, plus range checks for every `SMALLINT` enum column.
  - Foreign-key and lookup indexes. Indexes on low-selectivity or unqueried columns were deliberately skipped, and the README records why.
- **Core:**
  - Six entities with no navigation properties or attributes. `DateOnly` for `DATE`, `byte[]` for `ROWVERSION`, nullable where the column allows `NULL`.
  - Five `short`-backed enums: `UserType`, `PolicyStatus`, `ClaimStatus`, `PaymentStatus` and `ClaimHistoryField`.
- **Application:** six repository interfaces with `CancellationToken` on every method.
- **Infrastructure:**
  - Six Dapper repositories. Each command goes through a new `ProtectYouDbContext.CreateCommand` helper, so it always carries the active transaction and the cancellation token.
  - Database-generated values are written back onto the entity using `OUTPUT INSERTED`.
  - `ClaimRepository.UpdateAsync` uses `RowVersion` for optimistic concurrency.
- **Unit of Work and DI:** `IUnitOfWork` exposes the six repositories. `AddInfrastructure` registers them as scoped, one registration per service.
- **Tests:**
  - Updated the unit tests for the new constructor.
  - Added DI tests: single scoped registrations, and the Unit of Work exposing the scope's repository instances.
  - Added 30 SQL Server integration tests: schema, every repository, constraints, and Unit of Work commit, rollback and shared transaction. They run against a throwaway LocalDB database.

**Decisions the AI made where the brief was silent (documented in the README Assumptions):**

- **Enum values:**
  - `ClaimStatus` 1–8 follows the lifecycle order in the standards.
  - `PolicyStatus` is Active, Expired, Cancelled.
  - `PaymentStatus` is Pending, Completed, Failed, the three statuses named in the standards.
  - `ClaimHistoryField` lists the six claim fields that can change after creation.
- **Foreign-key nullability:** every foreign key is `NOT NULL` except `ClaimHistory.ActionTakenBy`, the only column the brief marked `NULL`. Consequence: `Claim.AdjusterId` must be set when a claim is created. Flagged for the user to confirm.
- **Timestamps:** creation timestamps come from the database (`SYSUTCDATETIME()`), including `Claim.CreatedOn`. That column has no `DEFAULT` in the brief, so the INSERT supplies `SYSUTCDATETIME()` instead of adding a default.
- **`ClaimRepository.UpdateAsync`:** changes only the mutable fields and returns `false` for a missing or concurrently modified claim rather than throwing.
- **Extra payment methods:** `IClaimPaymentRepository` has `GetByIdAsync` and `UpdateStatusAsync` in addition to the brief's examples, because a payment moves from Pending to Completed or Failed.
- **No document delete:** `IDocumentRepository` has no `DeleteAsync`. The brief made it conditional ("if appropriate"), and the README assumes documents are immutable once attached. The AI first implemented it, then removed it for this reason.
- **No custom date handler:** no Dapper type handler was added for `DateOnly`. The integration tests showed Dapper 2.1.100 with SqlClient 7.1.2 maps `DATE` to `DateOnly` natively.
- **No exception middleware:** centralized exception middleware was not added, because the task excluded API work. Outside Development, unhandled exceptions return a bare 500 without SQL details. This is recorded as a known limitation.

**Review:** I accepted these when I committed `9d01077`, including `Claim.AdjusterId` as `NOT NULL`. One changed later: centralized exception handling was added on 2026-12-13 ([Centralized error handling](#2026-12-13--centralized-error-handling)).

**Problems found and fixed during validation:**

- **Flaky ordering:** a claim-list test failed in one run. Two claims inserted back to back can share a `CreatedOn` value, so `ORDER BY CreatedOn DESC` was not deterministic. `ClaimNumber` was added as a tie-breaker, and the test no longer assumes insertion order.
- **Test data types:** xUnit does not convert integer `[InlineData]` values to `double?`, so those values were written as `double` literals.

**Outcome:** Accepted; committed in `9d01077`. The SQL then moved into query classes ([SQL moved into query classes; repeated connection handling removed](#2026-12-12--sql-moved-into-query-classes-repeated-connection-handling-removed)).

### 2026-12-12 — SQL moved into query classes; repeated connection handling removed

*In one line: I asked for SQL in constant query classes and less repeated connection code.*

**Prompt:** "make the sql queries into new files (consts), create file like ClaimQueries, and place all the queries as strings there as static. use them in the repo. also is there any way to eliminate the repeated getting connection??"

**What the AI did:**

- **Query classes:** added `Infrastructure/Queries/` with one `internal static` class per table (`UserQueries`, `PolicyQueries`, `ClaimQueries`, `ClaimHistoryQueries`, `ClaimPaymentQueries`, `DocumentQueries`).
  - Each query is a `public const string`, which in C# is implicitly static.
  - Each class shares its column list through a private `const` that the queries embed with const string interpolation.
  - The classes are `internal` so the SQL stays an Infrastructure detail.
- **Dapper wrappers:** added `QueryAsync`, `QuerySingleOrDefaultAsync`, `QuerySingleAsync`, `ExecuteScalarAsync` and `ExecuteAsync` to `ProtectYouDbContext`.
  - Each gets the scope's open connection and builds the command with the active transaction and cancellation token.
  - `CreateCommand` is now private, so repositories can't build a command that misses the transaction.
- **Repositories:** most methods are now one line; they no longer touch `DbConnection` or Dapper directly.
- **Tests:** the shared-transaction integration test now checks `@@TRANCOUNT` through the context's `ExecuteScalarAsync`.

**Alternative considered:** a `RepositoryBase` class holding the same helpers. Rejected, because the context already owns the connection and transaction, and a base class would add inheritance for no extra benefit.

**Outcome:** Accepted; committed in `12e47c2` together with the next entry.

### 2026-12-12 — Database models and AutoMapper

*In one line: Db models with AutoMapper; delivered without a build, which broke the tests (see section 5).*

**Prompt (summary):** introduce internal `Db`-prefixed models for the six tables, map them to Core entities with AutoMapper, and make the Dapper repositories use the models. Repository interfaces stay on Core entities. No schema, controller, or service changes.

**What the AI did:**

- **Models** in `Infrastructure/Models/`: `DbUser`, `DbPolicy`, `DbClaim`, `DbClaimHistory`, `DbClaimPayment`, `DbDocument`. Property names match the columns. Enums are `short`. The classes are `internal`, with `InternalsVisibleTo` for the test project, so the API project cannot reference them.
- **Profile** `Infrastructure/Mapping/DatabaseMappingProfile.cs`. Each pair is mapped both ways. Enum members are explicitly cast to and from `short`. Names that already match (including `DateOnly`, nullable decimals, `Guid?` and `byte[]` row version) use convention mapping.
- **Repositories** take `IMapper`. Reads query a `Db` model and map it to the entity, returning `null` before mapping when the row is missing. Writes map the entity to a `Db` model and pass that object to Dapper. `OUTPUT` results (`CreatedOn`, `RowVersion`, and the other generated timestamps) stay small private types, because they are not full rows.
- Enum filter parameters (`UserType`, `Status`, completed `PaymentStatus`) are passed as `short`, not as the enum.
- **DI:** `AddInfrastructure` calls `AddAutoMapper` once. `IMapper` is a singleton. Existing context, repository and Unit of Work registrations are unchanged.
- **Tests:** mapping round-trips for all six types (nullables, enums, row version) plus `AssertConfigurationIsValid`. A fake command records Dapper parameter `DbType`, so inserts and enum filters are checked to send `Int16` rather than an enum (`Int32`) or a name.

**Package choice:**

- AutoMapper **14.0.0** is MIT but NuGet reports three high-severity advisories (GHSA-rvv3-g6hj-g44x, GHSA-6vhm-j9h7-f9gh, GHSA-gpwp-5797-mjff).
- **16.3.0** is patched but its `net8.0` assets depend on `Microsoft.Extensions.*` 10.0.0.
- **15.1.4** is the patched 15.x release whose `net8.0` dependencies stay on 8.x (`Microsoft.Extensions.Logging.Abstractions` 8.0.0, `Microsoft.Extensions.Options` 8.0.0, `Microsoft.IdentityModel.JsonWebTokens` 8.14.0). Installed this version.
- 15.x is dual-licensed. No license key is in the repository. Without one, AutoMapper logs a warning and mapping still runs. `AUTOMAPPER_LICENSE_KEY` can be set outside the repo.

**Outcome:** committed by the user as `12e47c2` without the build and tests having been run. The next task found that the test project did not compile and that the `IMapper` lifetime stated above was wrong (see "Mistakes made by the AI" and the next entry).

### 2026-12-12 — Milestone 1: Claims Listing API (`GET /api/v1/claims`)

*In one line: The AI planned the list endpoint; I approved it with required changes.*

**Prompt (summary):** the AI first inspected the repository and proposed a plan for a claims listing endpoint with filtering, server-side pagination and sorting. The user approved it with mandatory adjustments:

- Compute OFFSET with `long` arithmetic and test `int.MaxValue` as the page number.
- Repository methods take `ClaimListCriteria`, never the API query DTO.
- Document `AdjusterId` as a client-supplied development filter, not authorization.
- Verify literal LIKE escaping of `%`, `_`, `[` and `\`.
- Keep the fixed sort `CreatedOn DESC, ClaimNumber DESC`.
- Leave the two existing unbounded list methods unchanged.
- No schema change, no CQRS, no MediatR, no unnecessary packages.
- Propagate cancellation tokens through every layer.
- No business logic in the controller.
- Do not commit.

The required order was Application, then Infrastructure, then API and DI, then tests and documentation.

**What the AI did:**

- **Application:**
  - DTOs `ClaimListQuery` (HTTP query shape, defaults page 1 and size 10, limit constants), `ClaimListCriteria` (validated and normalised; `Offset` is `((long)PageNumber - 1) * PageSize`), `ClaimListItem`, `PagedResult<T>` (computes `TotalPages` with `long` arithmetic) and `ServiceResult<T>`, which carries either a value or validation errors keyed by field.
  - `ClaimListQueryValidator`, a plain C# class. Its rules: `AdjusterId` must not be the empty GUID; `ClaimStatus` must be defined; `IncidentDateFrom` must be on or before `IncidentDateTo`; the trimmed claim number can be at most 50 characters; page number must be 1 or more; page size must be 1 to 100. It reports every error at once, keyed by parameter name.
  - `IClaimService` and `ClaimService`. The service validates the query, returns the errors without calling the repository when it is invalid, and otherwise builds `ClaimListCriteria` (trimming the claim number, with blank meaning no search) and calls `SearchAsync` with the caller's token.
  - `AddApplication()` registers the validator as a singleton and `IClaimService` as scoped. Application now references `Microsoft.Extensions.DependencyInjection.Abstractions` 8.0.2, the same version Infrastructure already used.
  - `IClaimRepository.SearchAsync(ClaimListCriteria, CancellationToken)` was added. Existing members, including `GetClaimsByAdjusterAsync` and `GetClaimsByStatusAsync`, are unchanged.
- **Infrastructure:**
  - The internal `DbClaimListItem` (with `Status` as `short`) and a `DbClaimListItem → ClaimListItem` map with an explicit `(ClaimStatus)` cast.
  - `ClaimQueries.CountClaims` and `ClaimQueries.SearchClaims` share a private `SearchFilter` WHERE fragment of `(@X IS NULL OR column …)` terms. The claim number is matched with `LIKE @ClaimNumberPattern ESCAPE '\'`. The page query orders by `CreatedOn DESC, ClaimNumber DESC` and uses `OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY`. Both queries use `OPTION (RECOMPILE)`, so a supplied adjuster or status filter can use its index.
  - `ClaimRepository.SearchAsync` builds one `DynamicParameters` with explicit types: `Guid`, `Int16` status, `Date`, `String` with a fixed size of 4000, `Int64` offset and `Int32` page size. It runs the count, skips the page query when the count is 0, and maps the rows with AutoMapper.
  - `ToContainsPattern` escapes `\` first, then `%`, `_` and `[`, and wraps the result in `%…%`.
- **API:**
  - `ClaimsController` binds `[FromQuery] ClaimListQuery` plus the request `CancellationToken`, calls the service, and returns `Ok(page)` or copies the errors into `ModelState` and returns `ValidationProblem(ModelState)`. It contains no other logic.
  - `Program.cs` calls `AddApplication()` and declares `public partial class Program`.
- **Tests:** two new projects, `ProtectYou.Application.Tests` (fake repository, no mocking library) and `ProtectYou.API.Tests` (`WebApplicationFactory<Program>`, with only `IClaimRepository` replaced by a recording fake, plus `Microsoft.AspNetCore.Mvc.Testing` 8.0.34). Both were added to the solution's `tests` folder. Infrastructure tests were added for the mapping, the search parameters, the escaping helper and 16 SQL Server search scenarios. See section 7.

**Problems found while running the tests, all coming from the previous (AutoMapper) commit:**

1. `TestMappers` used `new MapperConfiguration(cfg => …)`, which AutoMapper 15 removed, so the test project did not compile. Fixed by passing `NullLoggerFactory.Instance`.
2. AutoMapper 15's `AddAutoMapper` resolves `ILoggerFactory` from DI. The ASP.NET Core host provides it, but the bare `ServiceCollection` in `InfrastructureRegistrationTests` and `SqlServerDatabaseFixture` did not, so 9 tests failed. Fixed by registering `NullLoggerFactory` in those two test setups. Production registration is unchanged.
3. `AddInfrastructure_RegistersEachServiceExactlyOnceWithItsLifetime` expected `IMapper` to be a singleton. AutoMapper registers `IMapper` as **transient** and the configuration (`IConfigurationProvider`) as singleton. The test now checks both actual lifetimes. The misleading "Singleton mapper" comment in `AddInfrastructure` and the README row were corrected. Behaviour is unchanged.

**Problem found in the new code:** the first API test run failed 11 tests, because a `[Produces("application/json")]` attribute on the controller forced `400` responses to `application/json` instead of `application/problem+json`. The attribute was removed.

**Decisions and assumptions (minor, documented rather than asked):**

- `ServiceResult<T>` was introduced so the service can return validation errors without throwing, as the standards require. It is generic so later endpoints can reuse it.
- `ClaimStatus` is serialized as a number (the ASP.NET Core default). Adding `JsonStringEnumConverter` would change the API contract globally, so it was not done.
- Query binding accepts both status names and numbers. Unparseable values are rejected by model binding with the same `ValidationProblemDetails` shape.
- The claim-number match follows the database collation. Under the default collation it is case-insensitive.

**Review:** I accepted these when I committed `05c282e`. `ServiceResult<T>` later gained not-found and conflict outcomes ([Milestone 2](#2026-12-13--milestone-2-claim-details-and-status-transitions)).

**Outcome:** accepted. The user reviewed and committed it (`05c282e`).

### 2026-12-13 — Repository review against the assessment brief

*In one line: The AI reviewed the repo against the brief and rated the database setup about 6.5/10.*

**Prompt (summary):** the user pasted the assessment brief and asked for a review of the whole repository, then for a rating of the database setup against the brief.

**What the AI reported (no code changed):** strong transaction and concurrency foundations, but gaps against the brief. There is no market or claim-type dimension, and no repairer communication table. The list returns raw IDs only. Liability exposure is not modelled. `ServiceResult` has no 404/409 outcome. There is no seed data and no create-database step. Three journal statements were stale (corrected in the next task). It rated the database setup about 6.5/10: about 8–9 for engineering, 5–6 for fit with the domain.

**Outcome:** used as input. The user chose to build claim details and status transitions next. The data-model gaps (market, claim type, repairer communication) remain open.

### 2026-12-13 — Milestone 2: Claim details and status transitions

*In one line: Details and status endpoints; the AI found no identity stub existed and asked me how to handle it.*

**Prompt (summary):** implement `GET /api/v1/claims/{claimId}` (claim, claimant, adjuster, policy, payment summary with settled and remaining amounts, documents, history newest first; `200`/`400`/`404`; no N+1; missing related records must not fail the response) and `POST /api/v1/claims/{claimId}/status` (`newStatus`, `reason`, `rowVersion`; the transition matrix enforced in the Application layer; terminal states; acting adjuster validated "using the existing development identity stub"; history and update in one transaction; ROWVERSION conflict returns `409`). Write tests for 12 listed scenarios and update the README and journal. Inspect the repository rather than trusting the README. No financial assessment, payments, documents or repairer communication. Do not commit.

**What the AI found before coding:**

- **No development identity stub existed.** The AI searched `src` and `tests` for identity, current-user and header code and found nothing, so the brief's "existing" stub had to be created.
- **The standards' financial rules conflict with a matrix-only endpoint.** The standards derive Approved/PartiallyApproved from the amounts and PartiallySettled/Settled from completed payments. A matrix-only endpoint would let a claim become Approved with no approved amount, or Settled with no payments.
- **`ClaimHistory` had no column for the request's `reason`.**
- `ClaimStatus` is a `short`-backed enum (1–8) and `RowVersion` is `byte[]` (SQL `ROWVERSION`), so `rowVersion` travels as base64 in JSON.

**Human decisions (asked as a multiple-choice question; the user chose the AI's recommended option both times):**

1. **Identity:** an `X-Adjuster-Id` header behind an `ICurrentUser` abstraction. A missing or malformed header is `400`. The user must exist and be of type Adjuster, otherwise `400`. Any adjuster may transition any claim, not only the assigned one.
2. **Amount requirements:** enforce the amount conditions on top of the matrix (Approved: approved = estimated liability; PartiallyApproved: approved < estimated liability; PartiallySettled: 0 < completed payments < approved; Settled: completed payments = approved). A failed condition is a `409`.

**What the AI did:**

- **Application:**
  - `ServiceResult<T>` gained a `Status` (`Success`, `Invalid`, `NotFound`, `Conflict`) and a `ServiceError` (code, title, detail) with stable codes in `ServiceErrorCodes`. Existing callers are unaffected.
  - `Rules/ClaimStatusTransitions` (the matrix), `Rules/ClaimStatusRequirements` (the amount conditions, with invariant-culture messages) and `Rules/ClaimSettlement` (settled = completed payments; remaining = approved − settled, or null).
  - `ICurrentUser`, the details DTOs (`ClaimDetails` and its nested summaries), `UpdateClaimStatusRequest`, `ClaimStatusUpdateResult` and `UpdateClaimStatusRequestValidator`.
  - `ClaimDetailsService`: a fixed seven single-key queries through the existing repositories, hand-mapped to DTOs. History is reversed to newest first. Document storage path and server file name are not exposed.
  - `ClaimStatusService`: validate, then check the actor, then begin a transaction. Inside it: claim exists (404), supplied row version matches (409), transition allowed (409), amount requirements met (409), ROWVERSION-guarded update (409 on zero rows), history insert, commit. Any non-success result rolls back. An exception rolls back with `CancellationToken.None` and is rethrown.
  - `AddApplication` registers both services and the validator.
- **Core / Infrastructure / database:** `ClaimHistory.Reason` on the entity, `DbClaimHistory` and both history queries. New re-runnable script `007_Add_ClaimHistory_Reason.sql` (`NVARCHAR(500) NULL`), added as a new script rather than an edit to `004` so existing databases upgrade.
- **API:**
  - `ClaimsController` gained the two actions and one `ToErrorResult` mapping (`400` `ValidationProblemDetails`; `404`/`409` `ProblemDetails` with a `code` extension). The list action now uses the same mapping, with unchanged behaviour.
  - `Identity/HeaderCurrentUser` plus `AddDevelopmentIdentityStub()`.
  - The route is `{claimId}` without `:guid`, so a malformed ID is `400`, not `404`.
  - `.http` examples added.
- **Tests:**
  - An `InMemoryUnitOfWork` and `ClaimScenario` in `Application.Tests/Fakes`, linked into `API.Tests` with `<Compile Include … Link>` rather than copied.
  - Infrastructure integration tests drive the real services through the real unit of work. Small decorators simulate a concurrent edit between read and write (an `UPDATE` on a separate connection) and a SQL foreign-key failure on the history insert.

**Decisions the AI made without asking (minor, documented in the README):**

- **Rules in Application, not Core.** The README had said Core holds the state machine. The prompt said to enforce the matrix in the Application layer, so the rules live in `Application/Rules`, and the README's project responsibilities were corrected.
- **Separate services.** `ClaimDetailsService` and `ClaimStatusService` are new, rather than extensions of `ClaimService`, so the list service and its tests stay untouched.
- **Fixed queries.** Details use seven fixed queries through existing repositories, rather than a new joined or `QueryMultiple` query, to reuse tested code. This is not N+1. The trade-off, a non-transactional read, is recorded as a limitation.
- **Concurrency is checked first.** A stale row version is reported before an invalid transition.
- **Settled amount, two ways.** The status check uses the existing SQL completed-payment sum; the details endpoint sums the loaded payment list with `ClaimSettlement`. Both count Completed only and are tested.
- **History values.** Status history stores enum names; the reason is optional and trimmed, with blank stored as null.
- **Zero approval.** An approved amount of zero does not satisfy Approved or PartiallyApproved.

**Review:** I accepted these when the batch was committed. Two changed later: the details read now runs in one SNAPSHOT transaction ([Error-handling review and consistent claim details](#2026-12-13--error-handling-review-and-consistent-claim-details)), and the status endpoint no longer reads the payment total, because it can no longer set financial statuses ([Status endpoint restricted to manual workflow transitions](#2026-12-13--status-endpoint-restricted-to-manual-workflow-transitions)).

**Outcome:** Accepted; committed in the batch of 27 commits made at 11:54–11:55 on 2026-12-13 (for example `1822017` script 007, `c03e181` rules, `b4e9dd7` details service, `9bb366d` status service). Before that commit, the next entry replaced the identity stub and the in-memory test fakes ([Current user as IUserContext; test fakes removed](#2026-12-13--current-user-as-iusercontext-test-fakes-removed)).

---

### 2026-12-13 — Current user as `IUserContext`; test fakes removed

*In one line: I asked about a static "AppContext"; the AI argued for a scoped `IUserContext`, and I cut the in-memory test fakes.*

**Prompt (summary):** the user asked what `InMemoryUnitOfWork`, `FixedCurrentUser` and `HeaderCurrentUser` were for, and whether the current logged-in user could live in something like an `AppContext` that is static for now. Then: "can we not make these many changes for testing purpose, i can connect with localdb while testing the APIs".

**AI explanation and advice:** `InMemoryUnitOfWork` was a test-only in-memory stand-in for the database used by the service and API tests; `FixedCurrentUser` and `HeaderCurrentUser` were the test and API implementations of `ICurrentUser`. The AI advised against a `static` class (shared across concurrent requests, not swappable, contrary to the standards' no-global-state rule) and against the name `AppContext` (clashes with `System.AppContext`), and proposed a scoped `IUserContext` returning a configured development user, with the header kept as an optional Development-only override. The user agreed.

**User decisions (asked by the AI):**
1. **Milestone 2 tests: "Fewer tests, manual LocalDB".** Delete the in-memory fakes and the service and API tests built on them; keep the pure rule tests and the SQL Server integration tests; the user checks the endpoints manually against LocalDB.
2. **Milestone 1 list API tests: "Convert to LocalDB as well".** Delete the committed `RecordingClaimRepository` fake and run the API tests against a throwaway LocalDB database.

**Changes:**
- `ICurrentUser` renamed to `IUserContext` (Application). `HeaderCurrentUser` and `AddDevelopmentIdentityStub()` replaced by `DevelopmentUserContext`, `DevelopmentUserOptions` (section `DevelopmentUser`) and `AddDevelopmentUserContext()` in the API. `appsettings.Development.json` gains `"DevelopmentUser": { "UserId": null }`, to be set to an adjuster's ID.
- `DevelopmentUserContext` returns the configured user; in the Development environment only, an `X-Adjuster-Id` header (a single non-empty GUID) overrides it, and a malformed header yields no user (`400` for `ActingUserId`).
- Deleted: `InMemoryUnitOfWork`, `ClaimScenario`, `FixedCurrentUser`, `ClaimStatusServiceTests`, `ClaimDetailsServiceTests`, `ClaimDetailsAndStatusApiTests` (all new in Milestone 2) and the committed `RecordingClaimRepository`.
- `ClaimsApiFactory` now points the real API at the throwaway database; the API test project links `SqlServerDatabaseFixture` and `TestClaims` and copies the `database/*.sql` scripts. `ClaimsControllerTests` seeds claims through the real repositories and asserts on HTTP responses.
- Coverage lost, by the user's choice: the list API's cancellation-token and "repository not called on a 400" assertions; the committed `AddApplication_ResolvesClaimService…` test (resolution is now exercised by the API tests hosting the real container); all automated API-level checks of the details and status endpoints; any test of `DevelopmentUserContext`.
- The `ClaimWorkflowIntegrationTests` use a small private `TestUserContext` instead of the deleted `FixedCurrentUser`.
- README, `.http` file and this journal updated.

**Outcome:** Accepted; committed in `81f977d` (development user) and `9783556` (API tests on a throwaway LocalDB database).

### 2026-12-13 — One-file database setup with demo data

*In one line: I asked for one setup script with demo data so others can create the database.*

**Prompt (summary):** "Give me a single file script, so that i can run it and create all the mentioned tables and also give me some dummy data into those tables as well. We can place this file, so that the other persons can also arrange the data."

**AI decisions:**
- **Location `database/setup/ProtectYou_Setup.sql`, not `database/`.** Both test projects copy and run every top-level `database/*.sql` file against their throwaway databases; a seed script there would have been run by the tests. The subfolder keeps demo data out of the tests.
- **One self-contained file.** It creates the `ProtectYou` database if missing (so it runs from `master` with no `-d`), then the six tables with the same definitions as 001–007, then the data. The numbered scripts stay the source of truth for the schema; the header says to mirror new numbered scripts in it.
- **Re-runnable without overwriting.** Every demo row has a fixed, readable GUID (`AD…` adjusters, `C1…` claimants, `CA…` claims, and so on) and is inserted only if neither its ID nor its unique natural key (email, policy number, claim number) exists. Existing rows are never updated or deleted, so changes made through the API survive a re-run. The inserts run in one transaction with `XACT_ABORT`. It uses plain T-SQL (no `sqlcmd`-only commands), so it also runs in SSMS.
- **Data shaped for the brief and the API rules.** Six markets via policy currency (GBP, EUR, USD, SGD, AUD, INR), motor and property claims, all eight statuses, history consistent with each claim's path (status names, reasons, `UpdatedOn` equal to the last history entry), Pending and Failed payments alongside Completed ones, and document metadata (no files). Several claims are prepared to demonstrate a specific `200` or `409` transition.
- **`DevelopmentUser:UserId` in `appsettings.Development.json` now defaults to the first demo adjuster**, and the `.http` file's sample IDs point at demo data, so the endpoints work immediately after running the script. Not asked for explicitly; it removes the manual step the previous change introduced.

**Review:** I accepted these when I committed `75c0bbb`.

**Outcome:** Accepted; committed in `75c0bbb`. The AI did not run the script against my `ProtectYou` database.

### 2026-12-13 — Development connection string moved to `localhost`

*In one line: My API could not open the database; I chose `localhost` over the AI's LocalDB recommendation.*

**Problem reported by the user:** the API failed with `Cannot open database "ProtectYou" requested by the login. The login failed.` after the user created the database in SSMS.

**AI diagnosis (read-only checks):** SSMS was connected to the default instance `LAPTOP-GG2P7LMA` (`localhost`), which had `ProtectYou` with all six tables, the `Reason` column and 12 claims. The API runs in Development, where `appsettings.Development.json` pointed at `(localdb)\MSSQLLocalDB`, a separate instance with no `ProtectYou` database. The AI offered two fixes (point Development at `localhost`, or create the database on LocalDB with the setup script).

**User decision:** change the Development connection string to `localhost`. The AI had recommended LocalDB, to match the README for reviewers; the user's database is on `localhost`.

**Changes:** `appsettings.Development.json` now uses `Server=localhost;Database=ProtectYou;…` (the same as `appsettings.json`). README connection table, prerequisites, setup and schema commands updated to `localhost`, with the LocalDB override documented and the error message explained. The integration tests are unaffected (they still default to LocalDB for their throwaway databases).

**Validation:** not re-run by the AI; the API restart against `localhost` is for the user to confirm.

**Outcome:** Accepted; committed in `81f977d`.

### 2026-12-13 — Milestone 3: Financial assessment, approval, payments and history

*In one line: Assessment, approval and payments; I required locking because "RowVersion alone is not sufficient".*

**Prompt (summary):** implement `PUT /api/v1/claims/{claimId}/financial-assessment`, `POST …/approval`, `POST …/payments`, `GET …/payments` and `GET …/history`, following the existing patterns without duplicating logic. Explicit requirements: approval derives Approved/PartiallyApproved from the amount; only completed payments count; cumulative payments never exceed the approved amount; a SQL Server locking strategy so two simultaneous payments cannot both pass the limit check ("RowVersion alone is not sufficient"); every write atomic with its history; isolated test databases only; no commit.

**AI inspection first:** read the status and details services, `ClaimErrors`, the rules, the validator, `IClaimRepository`/`IClaimPaymentRepository`/`IClaimHistoryRepository`, their SQL, `ProtectYouDbContext` (default READ COMMITTED transactions), the controller and the integration tests. Found: `UPDATE … WHERE RowVersion` already returns the new `UpdatedOn`/`RowVersion`; `ClaimPayment.PaymentReference` has no unique constraint; `ClaimHistoryField` has no payment value; the transaction, acting-adjuster, history-entry and request-validation code in `ClaimStatusService` would otherwise have been copied three times.

**AI decisions (not put to the user; recorded in the README):**
- **Shared helpers instead of copies.** `UnitOfWorkTransactions.ExecuteInTransactionAsync` (commit on success, rollback on failure or exception, non-cancellable rollback), `ActingAdjuster`, `ClaimHistoryEntries` (status names, invariant `0.00` amounts, trimmed reason), `ClaimMappings` and `ValidationErrorBuilder` (claim ID, row version, text length, acting user, `DECIMAL(18,2)` amounts). `ClaimStatusService`, `ClaimDetailsService` and `UpdateClaimStatusRequestValidator` were refactored onto them with unchanged behaviour and messages; their existing tests pass unchanged.
- **Assessable states: UnderReview and PendingInformation.** Submitted must be taken into review first; after approval the liability is fixed because Approved/PartiallyApproved are defined against it. A liability below an existing approved amount is refused (`409`), which also keeps the CHECK constraint from firing. `PUT` replaces the assessment (a null repairer estimate clears it). An unchanged assessment writes nothing.
- **Approval** reuses the lifecycle (`CanApprove` = Approved and PartiallyApproved both allowed next, that is UnderReview) and returns `InvalidStatusTransition` otherwise. "Assessed" is defined as estimated liability > 0 (`FinancialAssessmentRequired`). Two history entries (ApprovedAmount, Status) share the reason.
- **Payments:** allowed in Approved, PartiallyApproved and PartiallySettled with an approved amount > 0; Rejected, Settled and pre-approval statuses get `PaymentNotAllowed`. Pending and failed payments are stored, not counted and not limited. Completed payments get `PaymentDate` = UTC now.
- **Locking strategy:** new `IClaimRepository.GetByIdForUpdateAsync` (`WITH (UPDLOCK, ROWLOCK)`, throws outside a transaction). The payment transaction locks the claim row first, then checks row version and status, reads the completed total, checks the limit, inserts, recalculates, updates the claim and writes history. Update locks are mutually exclusive, so a second payment for the same claim waits and then sees the committed total; different claims do not block each other. The claim is updated on every payment (even with no status change) so its row version moves on; this also closes the Milestone 2 limitation where a status change could read a stale payment total.
- **Status codes:** state-dependent amount rules are `409` with new codes (`AssessmentNotAllowed`, `FinancialAssessmentRequired`, `ApprovalAmountExceedsLimit`, `PaymentNotAllowed`, `PaymentLimitExceeded`); request-only rules are `400`. `POST …/payments` returns `201` (no Location header, as there is no single-payment endpoint).
- **Not done, recorded as limitations:** payment-reference uniqueness (the schema does not support it, so the requested duplicate-reference test was not applicable), completing a pending payment, history for payments that do not change the status, removing the manual approval and settlement transitions from `POST …/status` (kept for backward compatibility).
- **Backward-compatible additions only:** `ClaimPaymentItem.CreatedOn` (also appears in claim details), a new `IClaimRepository` method, new controller constructor dependencies.

**Review:** I accepted these when the batch was committed. Later entries changed four of them: the status endpoint lost its approval and settlement transitions ([Status endpoint restricted to manual workflow transitions](#2026-12-13--status-endpoint-restricted-to-manual-workflow-transitions)); duplicate payments are handled with an idempotency key, not a unique reference ([Payment idempotency](#2026-12-13--payment-idempotency)); pending payments can now be completed or failed ([Payment status lifecycle](#2026-12-13--payment-status-lifecycle)); and pending and failed payments are now limited to the approved amount ([Approved-amount limit enforced by the API for every payment](#2026-12-13--approved-amount-limit-enforced-by-the-api-for-every-payment)).

**Tests (following the user's earlier preference for no in-memory fakes):** pure unit tests for the validators and rules; 45 new SQL Server integration tests (`ClaimFinancialIntegrationTests`). They include a lock test: another connection holds the claim's update lock, the payment request is shown to be still blocked after 1 s, the holder commits a payment, and the waiting request then fails the limit against the new total. There is also a 5-way concurrent payment test. 6 new API tests run on LocalDB. The test-only doubles from `ClaimWorkflowIntegrationTests` (`TestUserContext`, `ForeignKeyViolatingHistoryRepository`, the unit-of-work builder) were moved unchanged into `IntegrationTestDoubles.cs` so both test classes share them. `ClaimsApiFactory` gained an optional current-user parameter.

**Also updated:** README (endpoints, examples, check order, error codes, transaction and locking strategy, rule status, limitations, assumptions) and the `ProtectYou.API.http` examples on demo claim `CLM-2026-0005`.

**Outcome:** Accepted; committed in `4e6aef2` (assessment and approval), `98e3dc7` (payments) and `9e060bd` (claim row locking), part of the 11:54–11:55 batch. Not exercised manually against the `ProtectYou` database.

---

### 2026-12-13 — Status endpoint restricted to manual workflow transitions

*In one line: I spotted that the status endpoint could bypass the approval and payment workflows, and had it restricted.*

**Prompt (summary):** `POST …/status` could set Approved, PartiallyApproved, PartiallySettled and Settled when the stored amounts supported them, bypassing the approval and payment workflows. Restrict it to Submitted → UnderReview, UnderReview → PendingInformation or Rejected, PendingInformation → UnderReview; approval statuses only via `POST …/approval`, settlement statuses only via payments; keep the financial and status invariants; add tests proving direct attempts are rejected; do not change the identity implementation; no commit.

**AI inspection first:** `ClaimStatusService` checked the lifecycle matrix, then read the completed-payment total and applied `ClaimStatusRequirements` (`409 StatusRequirementsNotMet`). `ClaimFinancialRules.CanApprove` uses the same matrix, so the matrix itself had to stay complete; restricting it would have broken approval. The approval and payment services set the status from the amounts without re-checking the matrix.

**AI decisions (explained to the user before implementing; the user did not object):**
- **Restriction in the request validator, matrix unchanged.** New `ClaimStatusTransitions.ManuallySettableStatuses` (UnderReview, PendingInformation, Rejected). Any other `newStatus` is `400` keyed `NewStatus`, with a message naming the endpoint that sets it. `400` rather than `409` because the request is invalid for this endpoint whatever the claim's state, and the check runs before any database access.
- **`StatusRequirementsNotMet` removed** (error code, `ClaimErrors.RequirementsNotMet`, `ClaimStatusRequirements.RequiresSettledAmount`) because the status endpoint can no longer reach a financial status; it also no longer reads the payment total.
- **Invariant guard in the workflows.** New internal `ClaimStatusInvariant.Ensure`, called by the approval and payment services after deriving the status: the move must be in the matrix and `ClaimStatusRequirements` must be met, otherwise `InvalidOperationException` (rollback, `500`). The existing checks already guarantee this, so it should never fire; it protects against a future change to either derivation.
- **Breaking change recorded:** `POST …/status` with the four financial statuses was `200`/`409` and is now `400`.
- **Demo data unchanged;** the setup script's comments and the README demo table now point at the approval and payment endpoints.
- `IUserContext` and `DevelopmentUserContext` untouched.

**Review:** I accepted these when I committed `9bb366d`, including the breaking change.

**Tests:** validator unit tests (manual statuses accepted, each financial status rejected with its route, Submitted rejected); transition tests pinning the settable statuses and the exact four manual moves. `ClaimWorkflowIntegrationTests.StatusChange_ToSettled_UsesCompletedPaymentsFromSqlServer` was replaced by SQL Server tests: each financial status rejected even when the amounts would support it (status, row version, `UpdatedOn` and history unchanged), the three manual transitions persisted with history, and six manual statuses outside the lifecycle rejected with `409`. Two API tests: `400` for each financial status with the route in `errors.NewStatus`, and `200` for UnderReview → PendingInformation.

**Outcome:** Accepted; committed in `9bb366d`.

---

### 2026-12-13 — Payment idempotency

*In one line: I asked for protection against duplicate payments on retry; the AI chose an idempotency key.*

**Prompt (summary):** retrying `POST …/payments` can create duplicates because payment references are not unique. Evaluate an idempotency key against a unique payment reference, recommend the smallest reliable solution, replay the original result for the same key and payload, reject a reused key with a different payload, make concurrent same-key requests safe, add database-level protection and tests. Payment references must not be assumed globally unique. Explain schema changes before implementing; no commit.

**AI inspection first:** `ClaimPayment` has only its primary key; `PaymentReference` is optional and not unique. Finding reported to the user: a blind retry with the same body is already rejected (`409 ConcurrencyConflict`) because the first payment changed the claim's row version, so the real gaps are that the client cannot learn the outcome, and that reloading and resending creates a duplicate.

**AI decisions (explained to the user before implementing):**
- **Idempotency key, not a unique reference:** references come from external systems, may repeat or be missing, and a constraint cannot return the original result.
- **New table `ClaimPaymentIdempotency` (script 008)** rather than columns on `ClaimPayment`, so the payment row stays a domain record and the original response can be stored. PK `(ClaimId, IdempotencyKey)` (database guarantee of one payment per key and claim), unique `PaymentId`, binary collation (case-sensitive keys), `ResponseJson` snapshot.
- **Header `Idempotency-Key`, optional** (backward compatible), 1–100 visible ASCII characters.
- **Order inside the transaction:** claim-row lock, then key lookup, then the row-version check, so a retry with the now-stale row version is still replayed and concurrent same-key requests are serialized by the existing lock.
- **"Same request"** = same amount, payment status and trimmed reference. The row version is excluded (it is a precondition, not payment content), so a client that reloaded and resent with the same key gets the replay instead of a duplicate. Compared against the stored snapshot, so no request-hash column was needed.
- **Replay** returns the original `201` body with `replayed: true` and header `Idempotent-Replayed: true`. Only successful requests are stored. Reuse with a different payload is `409 IdempotencyKeyReused`.
- Keys are scoped to a claim. Stored keys are not purged (recorded as a limitation).

**Review:** I accepted these when I committed `b9f8eaa` and `98e3dc7`.

**Tests:** validator unit tests for the key format; SQL Server integration tests for retry (same payment ID and response, one payment, one key row), replay after later payments (original snapshot, not the current state), four reused-key payloads (`409`, nothing written), a failed request not storing its key, a 5-way same-key race (one payment, four replays), a lock test (a same-key request waits on the claim lock while another transaction records the key, then replays it), claim scoping and case sensitivity, and the primary key rejecting a duplicate inserted through the repository (SQL error 2627). API tests: replay with header and identical payment ID and row version; reused key `409`; invalid key `400`. Schema tests updated for the seventh table.

**Outcome:** Accepted; committed in `b9f8eaa` (script 008) and `98e3dc7`.

---

### 2026-12-13 — Centralized error handling

*In one line: I asked how errors would be handled; the AI added a global ProblemDetails handler.*

**Prompt (summary):** sent by the user while the idempotency work was in progress: "implement error handling in this. how u gonna handle errors."

**AI inspection first:** expected outcomes were already values (`ServiceResult` mapped to 400/404/409 `ProblemDetails`); transactions roll back on exceptions (`UnitOfWorkTransactions`); but any exception (SQL errors, a broken `ClaimStatusInvariant`) reached ASP.NET Core's default handling: a bare `500` outside Development, the developer exception page in Development. `src/ProtectYou.API/Middleware/` held only `.gitkeep`.

**AI decisions (not put to the user):**
- **`GlobalExceptionHandler : IExceptionHandler`** (built into .NET 8, no package), registered with `AddProblemDetails` so every error body is `application/problem+json` with `traceId`; `UseExceptionHandler` first in the pipeline, plus `UseStatusCodePages` for empty 404/405 responses. Exception messages, SQL and stack traces are logged, never returned, in any environment.
- **Classification in Infrastructure** (`DatabaseError.Classify`, searches inner exceptions) so the API does not depend on SQL Server error numbers: transient (1205, 1222, -2) → `503 TransientDatabaseError` with `Retry-After: 1`; unavailable (4060, 18456, network errors) → `503 DatabaseUnavailable` with `Retry-After: 30`; unique violations (2627, 2601) → `409 DuplicateRecord`; anything else → `500 UnexpectedError`. A client-aborted request → `499`, logged at Information.
- **No automatic server-side retry** of transient errors: a retry would re-run business checks the client has not seen; clients retry (payments safely, with the idempotency key).

**Review:** I accepted these when I committed `bdf6dc6`. The next review kept them ([Error-handling review and consistent claim details](#2026-12-13--error-handling-review-and-consistent-claim-details)).

**Tests:** `DatabaseErrorTests` provokes real SQL Server errors on the test database (duplicate key 2627, command timeout -2, missing database 4060, divide by zero 8134 → not classified, wrapped exception, non-SQL exception). `ErrorHandlingTests` hosts the real API: a database that cannot be opened → `503` with `Retry-After`, `code`, `traceId`, and no SQL message or database name in the body; a throwing service (test double registered with `ConfigureTestServices`) → `500 UnexpectedError` without the exception message; unknown route → `404` problem details. Deadlock (1205) was not provoked in a test.

**Outcome:** Accepted; committed in `bdf6dc6`.

---

### 2026-12-13 — Payment status lifecycle

*In one line: Pending payments can now be completed or failed; I stopped the AI's repeated test runs.*

**Prompt (summary):** a pending payment cannot later be completed or failed. Add the smallest appropriate solution: an endpoint to update a payment's status, Pending → Completed or Failed only, terminal statuses final, recalculate settlement and the claim status on completion, payment, claim and history in one transaction, row-version protection, tests for valid and invalid transitions, stale row versions, rollback and concurrent updates. Explain the endpoint and DTOs before implementing; no commit. (The user also stopped the AI's repeated test runs investigating an intermittent test failure; see below.)

**AI inspection first:** no row version on `ClaimPayment`; `IClaimPaymentRepository.UpdateStatusAsync` existed, unguarded, used only by a repository test; every payment write already locks the claim row and moves the claim's row version; `ClaimHistoryField` had no payment value (CHECK 1–6).

**AI decisions (explained to the user before implementing):**
- **`POST /api/v1/claims/{claimId}/payments/{paymentId}/status`**, request `UpdatePaymentStatusRequest` (`paymentStatus` 2 or 3, optional `paymentReference` that replaces the stored one when supplied, optional `reason` ≤ 300, the **claim's** `rowVersion`), response `PaymentStatusUpdateResult` (payment, previous payment status, previous and new claim status, approved/settled/remaining, `updatedOn`, `rowVersion`). Implemented in the existing `ClaimPaymentService`.
- **Concurrency without a schema change:** the claim's row version and the claim-row update lock (shared with payment recording) cover payments as part of the claim aggregate; the repository update became compare-and-set (`WHERE … AND ClaimId = @ClaimId AND PaymentStatus = @ExpectedStatus`) as a second guard.
- **Rules:** Pending is never a target (`400`); a final payment is `409 InvalidPaymentStatusTransition`; a payment of another claim is `404 PaymentNotFound`; completing needs a payable claim (`409 PaymentNotAllowed`) and is checked against the approved amount at completion (`409 PaymentLimitExceeded`), because pending amounts were never limited; failing is allowed in any claim status and changes no amounts. The claim row is updated on every change so its row version moves on.
- **Audit (schema change, script 009):** `ClaimHistoryField.PaymentStatus = 7`, `CK_ClaimHistory_FieldName` widened to 1–7, so every payment status change is recorded even when the claim status does not change; the reason names the payment, amount and ID, then the client's reason (hence the 300-character limit inside the 500-character column).

**Review:** I accepted these when I committed `46ed8ea` and `98e3dc7`. The history tie-break column it proposed has not been built; no decision is recorded.

**Intermittent test failure (found, not fixed):** during the idempotency work, `ClaimWorkflowIntegrationTests.Details_ReturnClaimAndRelatedData_OnlyForTheRequestedClaim` failed once in three integration runs. Cause found by reading the code: history is ordered by `ActionTakenOn, ClaimHistoryId`, two entries written back to back can share an `ActionTakenOn`, and the tie-breaker is a random GUID. This is the existing known limitation; it also affects the new PaymentStatus + Status entries. Proposed fix (needs a schema change, not made without the user's decision): an increasing `BIGINT IDENTITY` column on `ClaimHistory` as the tie-breaker.

**Tests:** unit tests for every payment-status pair, terminal statuses and the validator; SQL Server integration tests for completion (partial and full settlement, both history entries, reference replaced or kept), failure (no settlement, one history entry), the four terminal transitions (`409`, nothing written), Pending as a target (`400`), completion above what remains (`409`, payment stays Pending), payment of another claim and missing claim (`404`), stale row version (`409`), rollback when the history insert fails (payment, claim and totals unchanged), concurrent completions of two pending payments that together exceed the approved amount (one succeeds), and three concurrent changes of the same payment (applied exactly once). One API test covering `400`, `404`, `200` shape and `409` for a second change. Repository test updated for the compare-and-set.

**Also updated:** README (endpoints, payment lifecycle, idempotency, error handling, error codes, schema, upgrade note for 008 and 009, limitations), the setup script (008, 009 and the widened CHECK), the `.http` examples.

**Outcome:** Accepted; committed in `46ed8ea` (script 009) and `98e3dc7`. Not exercised manually against the `ProtectYou` database; scripts 008 and 009 not applied there by the AI.

---

### 2026-12-13 — Error-handling review and consistent claim details

*In one line: I asked for consistent claim details; the AI explained the trade-offs and chose a SNAPSHOT read.*

**Prompt (summary):** implement centralized ProblemDetails exception handling; never expose SQL, connection strings, stack traces or exception details in production; keep the 400/404/409 contracts; log unexpected exceptions; review whether claim details can be read consistently with a suitable transaction or isolation strategy, without unnecessary abstractions or excessive locking; add tests; explain the consistency trade-offs before implementing; no commit.

**AI inspection first:** the centralized handler had already been built in the previous change (`GlobalExceptionHandler`, `DatabaseError.Classify`), so items 1–4 were reviewed rather than rebuilt. Gaps found: the tests ran only in the `Testing` environment, so nothing proved the handler answers before ASP.NET Core's developer exception page in Development; logging was untested; no test covered the 400/404 contracts together with the new handler. `ClaimDetailsService` ran seven queries with no transaction.

**Consistency trade-offs (explained to the user before implementing):** READ COMMITTED with separate queries or one batch is not consistent across queries; `READ_COMMITTED_SNAPSHOT` is per statement and changes every reader; REPEATABLE READ or SERIALIZABLE would hold shared locks that make payment writers wait and could deadlock with their `UPDLOCK`; comparing the claim row version before and after relies on every child write touching the claim row. **Chosen: one SNAPSHOT transaction for the details read only** (no shared locks, one point in time), at the cost of the tempdb version store and a database option.

**AI decisions:**
- `IUnitOfWork.BeginTransactionAsync(IsolationLevel, …)` overload (the existing method is unchanged) and an optional isolation level on the existing `ExecuteInTransactionAsync` helper; no new abstraction. Writes keep READ COMMITTED.
- Script `010_Enable_Snapshot_Isolation.sql` (`ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON`, guarded), also in the setup script. Recorded risk: the user's `ProtectYou` database returns `500` on claim details until 010 is run.
- `GET …/payments` and `GET …/history` left unchanged (reasons in the README).
- The existing `ConcurrentEditClaimRepository` test double now takes the concurrent write as a parameter, instead of adding a second double.

**Review:** I accepted these when the batch was committed.

**Tests:** a SQL Server test commits a payment, claim status change and history entry on another connection right after the details read has read the claim (5-second timeout, so a lock held by the reader would fail the test): the response contains none of it, the writer was not blocked, and the next read contains all of it. **Checked to detect the problem:** with the read temporarily switched back to READ COMMITTED, the test failed (`Assert.Empty() Failure`, the concurrent payment was included); restored, it passed. A schema test checks the snapshot option. API tests: the `500` body in **Production and Development** has exactly `type`, `title`, `status`, `detail`, `traceId`, `code` and no exception message, type or class name; the handler logs it once at Error with the exception; an unavailable database is logged at Warning with the `SqlException`; `400` (model binding) and `404` (`ClaimNotFound`) keep their shapes and `traceId`.

**Outcome:** Accepted; committed in `4e85ff7` (script 010), `b4e9dd7` and `bdf6dc6`. Script 010 not applied to the `ProtectYou` database by the AI.

---

### 2026-12-13 — Angular frontend engineering standards (documentation only)

*In one line: I wrote the frontend standards; the AI proposed and applied the conflicts it found.*

**Prompt (summary):** before implementing the Angular frontend, define explicit frontend standards: Angular 19, strict TypeScript, standalone components, Reactive Forms, RxJS, SCSS; a type-first folder structure (`components/`, `models/`, `services/`, `pipes/`, `interceptors/`, `guards/`, `layouts/`) grouped by entity inside; an abstract `ApiService` using `inject(HttpClient)` and an environment base URL, extended by `ClaimService`, `PaymentService`, `DocumentService` and `UserService`; explicit `Observable<T>` return types; OnPush components, signals, `takeUntilDestroyed`, `@if`/`@for`/`@switch` with `track`; a functional error interceptor that interprets ProblemDetails without automatic toasts and no auth interceptor; naming conventions; testing standards. Update the skill, the Cursor rule and the README; inspect first and propose conflicts; documentation only, no Angular code, no backend changes, no packages, no commit.

**AI inspection first:** read `.cursor/skills/protectyou-engineering-standards/SKILL.md` (its section 7 already had Angular guidance with a feature-first `core/`/`shared/`/`features/` layout), `.cursor/rules/engineering-standards.mdc` and the README (line "Planned addition: `src/ProtectYou.Web/` … `core/`, `shared/` and `features/`"). Checked the backend contract the frontend will consume: enums are serialized as numbers (no string enum converter), there is no CORS configuration, `rowVersion` is base64, payments accept an `Idempotency-Key` header, errors are ProblemDetails with a `code` extension and `traceId`, and there are no user or document endpoints.

**Conflicts and improvements proposed by the AI (applied; the user had asked for them to be proposed and then applied):**
- The user's type-first folder structure **replaces** the earlier feature-first layout in the skill and the README; all other earlier frontend guidance was kept and merged into the new section.
- `UserService` and `DocumentService` are created only when their backend endpoints exist (consistent with the existing "no placeholder implementations" rule).
- `ApiService` implements only the HTTP verbs in use (GET, POST, PUT), resolving the tension between "GET, POST, PUT, PATCH and DELETE where needed" and "no unnecessary abstractions".
- DTO naming `<backend contract name>Dto` (for example `UpdateClaimStatusRequestDto`), because the user's two examples used different patterns (`UpdateClaimStatusDto`, `ClaimStatusUpdateResultDto`).
- Contract-driven rules: numeric enums with the backend's values, ISO date strings, money displayed as returned and never recalculated, `rowVersion` sent back unchanged, `Idempotency-Key` generated once per payment submission and reused on retry, `ApiError` model with preserved `code`, case-insensitive mapping of field errors (the backend returns both `NewStatus` and `claimId` style keys).
- Local connectivity through the Angular dev-server proxy (`apiBaseUrl` `/api/v1`) because the API has no CORS; recorded as a README limitation instead of changing the backend.
- Routed components under `components/<feature>/` with a `-page` suffix, lazy-loaded with `loadComponent`.
- Testing with the Angular CLI defaults (Karma, Jasmine); workflow tests at component level with `HttpTestingController`; browser end-to-end tests deferred because they need a new package.

**Changes:** skill section 7 rewritten as "Angular Frontend Engineering Standards" (7.1–7.13) and a pointer added in section 9 "Frontend tests"; sections 1–6 and 8–12 (backend, business rules, security, AI instructions, scope, definition of done) unchanged. The always-applied Cursor rule now names section 7 as mandatory for frontend work. README: the planned frontend line updated, a "Frontend engineering standards (Planned frontend)" summary added under Solution Architecture, and a CORS limitation added.

**Validation:** documentation only; no code was built or tested. Checked that the skill's other sections are unchanged and that the files keep their CRLF line endings.

**Outcome:** committed (`08ced6f`–`12780b1`) and pushed to `main` after user review.

---

### 2026-12-13 — Angular 19 frontend scaffold

*In one line: The AI scaffolded the Angular 19 app on the real backend contract.*

**Prompt (summary):** scaffold the Angular 19 frontend following the new standards: strict TypeScript, standalone components, SCSS, `components/`, `models/`, `services/`, `pipes/`, `interceptors/`; an abstract `ApiService`; entity services only where backend functionality exists; environment-based API URL; a functional error interceptor that preserves ProblemDetails and codes without automatic toasts; routing and an application shell. Inspect the real backend contracts first; no claim features, no backend changes, no unnecessary libraries, no NgRx, no fake API responses, no commit. Run the build and stop for review.

**AI inspection first:** read `ClaimsController`, every Application DTO, the Core enums, the request validators, `GlobalExceptionHandler`, `ErrorHandlingExtensions`, `Program.cs` and `launchSettings.json`. Findings that shaped the code: JSON is camelCase with numeric enums (no string enum converter); `byte[] RowVersion` is a base64 string and `DateOnly` is `yyyy-MM-dd`; every write request (including payment status changes) carries the **claim's** `rowVersion`; errors are ProblemDetails with `code` and `traceId` extensions, `400` validation problems carry `errors` but no `code`, and `503` carries `Retry-After`; the `https` profile listens on `https://localhost:7097`; there is no CORS policy and no document or user endpoint.

**Tooling:** the globally installed Angular CLI is 21.1.1, so the project was created with `npx @angular/cli@19 new` (no SSR, SCSS, routing, strict, no git) to stay on Angular 19 (`@angular/*` 19.2, CLI 19.2.27, TypeScript 5.7), then `ng generate environments`.

**What was built (AI-generated, reviewed against the standards):**
- `services/api.service.ts`: abstract `ApiService` (`inject(HttpClient)`, `environment.apiBaseUrl`, protected typed `get`/`post`/`put`, `segment()` URL-encoding helper). No PATCH or DELETE because no endpoint uses them.
- `ClaimService` (list, details, status, financial assessment, approval, history) and `PaymentService` (payment history, record with a caller-supplied `Idempotency-Key`, payment status change). Explicit `Observable<…Dto>` return types. The list query sends only filters that have a value.
- 28 model files under `models/claim`, `payment`, `policy`, `user`, `document`, `common`, named `<backend name>Dto`, with readonly response properties and numeric enums copied from the backend (`ClaimStatus`, `PaymentStatus`, `PolicyStatus`, `ClaimHistoryField`). `ApiError`, `ApiErrorCode` (string enum of every backend code) and `ProblemDetailsDto` in `models/common`.
- `interceptors/error.interceptor.ts`: converts `HttpErrorResponse` to `ApiError` and rethrows; reads the untrusted body field by field; status `0` becomes a network error; non-ProblemDetails bodies still produce an `ApiError`; no toasts, no swallowing.
- `layouts/app-shell` (skip link, header, labelled navigation, `<main>` with the router outlet), lazy routes to a home page and a not-found page, `claimStatusLabel` and `paymentStatusLabel` pipes, global design tokens and focus styles in `styles.scss`.
- `proxy.conf.json` wired into `angular.json` `serve.options`; both environments use `apiBaseUrl: '/api/v1'`.
- The CLI's boilerplate `app.component.html`/`.scss` were removed and its README replaced with a short pointer to the root README.

**Decisions:**
- **Services but no screens.** The brief's "only where backend functionality exists" was read as: create `ClaimService` and `PaymentService` now (their endpoints exist), with no `DocumentService` or `UserService` (no endpoints). "Do not implement the actual claims features" was read as: no claim pages, forms or state yet.
- **Pipes added now** because the `pipes/` folder was requested and the standards forbid empty folders; status labels are the first pipes every claim screen needs.
- **`models/policy/`** was added alongside the example folders, because `ClaimPolicySummaryDto` and `PolicyStatus` belong to neither claim nor user.
- **`ApiError.code` stays `null`** when the backend sends no code (validation `400`, network failure) rather than inventing frontend codes; `isNetworkError` identifies network failures.
- **No new packages** beyond what `ng new` installs (Angular 19, RxJS, zone.js, Karma and Jasmine).

**Validation (executed):**

| Check | Result |
|---|---|
| `npx ng build` (production) | Succeeded; initial bundle 256.60 kB raw (73.69 kB transfer), two lazy page chunks, no warnings |
| `npx tsc -p tsconfig.spec.json --noEmit` and `npx tsc --noEmit -p tsconfig.json` (type-checks the services and models that no page imports yet, which `ng build` does not) | No errors |
| `npx ng test --watch=false --browsers=ChromeHeadless` | 26 of 26 passed (services with `HttpTestingController`, interceptor, pipes, shell, routes, not-found page, root component) |
| `ng serve` on port 4300 with the user's running API, read-only `GET` calls through the proxy | App shell `200`; `/api/v1/claims?pageSize=1` `200` with JSON; unknown claim `404` ProblemDetails with `code: ClaimNotFound` and `traceId`. The dev server was stopped afterwards. |

No backend code changed. No write calls were made to the API.

**Outcome:** Accepted; committed in `c9b876f`.

---

### 2026-12-13 — Claims caseload (first frontend feature)

*In one line: Caseload screen; I approved extending the list API and rejected a new adjusters endpoint.*

**Prompt (summary):** build the Claims Caseload screen on the actual `GET /api/v1/claims` contract: title and description, summary cards from real data where supported, claim-number search, status, adjuster and incident-date filters, a claims table, server-side pagination, status badges and a View details action; loading, empty and error-with-retry states, clear filters, responsive and accessible. No invented fields or fabricated metrics, no mock data in the app, no claim details or other workflows, no backend change unless a genuine blocker is reported first, no commit.

**AI inspection first:** re-read `ClaimsController.GetClaimsAsync`, `ClaimListQuery`, `ClaimListQueryValidator`, `ClaimListItem`, `PagedResult<T>`, `ClaimQueries.SearchClaims`/`CountClaims` and the claim-number escaping in `ClaimRepository`, the `User`/`Policy`/`Claim` scripts (all three foreign keys are `NOT NULL`) and section 7 of the standards.

**Blockers reported before coding (AI), and the user's decisions:**
1. The list returned only IDs (`adjusterId`, `claimedBy`, `policyId`) and no currency, so the table would show GUIDs and amounts without a currency across six markets. AI recommended extending the list response; **the user approved**.
2. An adjuster filter needs a list of adjusters, and there is no endpoint for one. AI recommended a new `GET /api/v1/adjusters`; **the user rejected it**: defer the adjuster filter for the MVP, do not add an adjusters endpoint or `UserService`, keep claim number, status and incident-date filters, still show `adjusterName` in the table, and document the deferral as a deliberate scope decision.

**Backend change (approved, additive):** `ClaimListItem` and `DbClaimListItem` gained `AdjusterName`, `ClaimantName`, `PolicyNumber` and `CurrencyCode`. `ClaimQueries.SearchClaims` now selects the page from `dbo.Claim` with the unchanged filter, order and `OFFSET`/`FETCH` in a derived table, then inner-joins only those rows to `dbo.[User]` (twice) and `dbo.Policy`. The filter fragment, `CountClaims`, the repository, service, validator and controller are unchanged; AutoMapper maps the new properties by name. Tests extended: the mapping unit test, the SQL Server search test (`Search_ByAdjuster_ReturnsOnlyThatAdjustersClaims_WithEveryListColumn`) and the API response-shape test (`Get_Returns200WithThePage_AndDefaultPaging`) now assert the four new fields.

**Frontend (AI-generated, reviewed against the standards):**
- `ClaimListItemDto` gained the four fields. `ClaimService.getStatusCounts` returns per-status counts from eight parallel single-row list requests (`forkJoin`, `totalCount`); it fails as a whole if any request fails.
- Models: `CLAIM_STATUSES` and `isClaimStatus` (claim-status enum file), `ClaimStatusCounts`, `ClaimCaseloadQuery`/`ClaimCaseloadFilters` (derived from `ClaimListQueryDto` with `Required<Omit<…>>`, not a duplicate DTO), `CaseloadSummaryCard`, `LoadState<T>`, and `toApiError` next to `isApiError`.
- Components under `components/claims/`: `claim-caseload-page` (routed at `/claims`; `/` redirects to it; the scaffold's home page was removed), `claim-caseload-summary`, `claim-caseload-filters` (typed reactive form, 300 ms debounce, date-range validator), `claim-caseload-table`, `claim-caseload-pagination`, `claim-status-badge`. All standalone, `OnPush`, signal inputs and outputs.
- The query (filters and paging) lives in the URL. The page reads `queryParamMap`, validates every value, and loads with `combineLatest` + `switchMap` into `LoadState` signals via `toSignal`; counts reload only when the claim-number or date filters change.
- Shared `.button` and `.visually-hidden` styles added to `styles.scss`; the shell navigation now has one "Caseload" entry.

**AI decisions (not specified by the user):** default page size 25 with 10/25/50 options; the six overview cards and their grouping (only single-status cards filter, since the API takes one status); counts ignore the status filter; the URL as the single source of the query; a separate "page past the end" state; the View link points to `/claims/{claimId}` although that route does not exist yet (it shows "Page not found" until claim details is built).

**Review:** I accepted these when I committed `1c6d823`. The View link's missing route was built next ([Claim details page (second frontend feature)](#2026-12-13--claim-details-page-second-frontend-feature)).

**Defect found during verification and fixed:** the first screenshots showed the table wider than its panel at 1440 px (View buttons cut off) and the whole page wider than a narrow viewport, because the shell's `<main>` (a flex item) grew to the table's minimum width. Fixed with `min-width: 0` on `<main>` and the panel, a wider `max-width`, tighter cell padding and narrower summary cards; re-checked with new screenshots.

**Validation (executed):**

| Check | Result |
|---|---|
| `dotnet build ProtectYou.sln` (to a separate artifacts folder; the user's API was running) | 0 errors, the 3 existing warnings |
| `dotnet test ProtectYou.sln` | 480 passed, 0 failed (Application 246, Infrastructure 197, API 37); throwaway LocalDB databases only |
| `npx ng test --watch=false --browsers=ChromeHeadless` | 50 of 50 passed (run before and after the layout fix) |
| `npx tsc --noEmit -p tsconfig.json` and `-p tsconfig.spec.json` | No errors |
| `npx ng build` (production) | Succeeded, no warnings; initial 300.24 kB raw (85.09 kB transfer), caseload chunk 71.19 kB lazy |
| Against a real API | AI started its own API from the new build on `https://localhost:7197` (the user's instance on 7097 runs the old code) against the `localhost` `ProtectYou` database, and `ng serve` on port 4300 with a temporary proxy to it. Read-only `GET`s only: the list returned the four new fields with real names and GBP, AUD, SGD, EUR, USD and INR currencies; headless Chrome screenshots at 1440 px (default and `claimStatus=2&claimNumber=CLM-2026`) and 520 px rendered the cards, filters, badges, currencies and pagination. Both processes were stopped afterwards; the user's API on 7097 was left running. |

Frontend tests added: `ClaimService.getStatusCounts` (eight requests, filters kept, failure); page workflow tests with `HttpTestingController` and the real router (loading skeleton then rows with names, badge, currency and link; counts requests; empty and filtered-empty states; API error with `traceId` and retry; debounced claim-number search resetting to page 1 and writing the URL; status filter from a card and Clear filters; Next page and page size without reloading counts; malformed URL values); filters (labels, debounce and trimming, invalid date range, Clear filters, no echo when updated from input); pagination; summary; status badge; updated route and not-found tests.

**Outcome:** Accepted; committed in `1c6d823`. The eight count requests were replaced before that commit ([One status-counts request instead of eight](#2026-12-13--one-status-counts-request-instead-of-eight)).

---

### 2026-12-13 — Caseload review fixes and refinements

*In one line: I reported empty name columns and wrong currency; the cause was a stale API build.*

**Prompt (summary):** fix empty Claimant, Policy and Adjuster columns and wrong currency formatting (use the backend `currencyCode` with `Intl.NumberFormat`, never hardcode or infer, report unreliable data); remove "across all markets"; compact summary cards; stage cards filter, show a selected state and clear on second click, with counts consistent with search and date filters; verify pagination; right-align money and improve alignment; verify the stage-to-status mapping and that counts cover the whole filtered dataset. No market functionality, no new dependencies, no unrelated backend changes, no commit.

**Root cause of the empty columns (verified, not assumed):** `GET https://localhost:7097/api/v1/claims` (the user's running API) returned items **without** `adjusterName`, `claimantName`, `policyNumber` and `currencyCode`: that process was started before the list change and runs the old build. The DTO, mapping, SQL and Angular bindings were correct; the same request against an API built from the current code (started by the AI on port 7197) returned all four fields. The wrong currency had the same cause: with `currencyCode` undefined, Angular's `CurrencyPipe` silently falls back to USD. **No backend change was needed; the user needs to restart the API.**

**Changes (AI-generated):**
- New `pipes/money.pipe.ts`: `Intl.NumberFormat` with the returned code (`style: 'currency'`, two decimals, locale from `LOCALE_ID`, formatters cached per code). `isCurrencyCode` accepts only well-formed ISO 4217 codes that `Intl` accepts; anything else is formatted as a plain number. `CurrencyPipe` is no longer used.
- Table: uses `money`; missing names show "Not available", a missing currency shows "Currency unknown", and a `role="status"` warning above the table counts rows with missing data and asks to check the API version. Column widths via `colgroup` and `table-layout: fixed` (name columns flexible), amount headers and cells right-aligned with tabular digits.
- Page description: "All motor and property claims, newest first…" (no market wording).
- Summary cards: smaller padding and type; selected card has a stronger background, primary label colour and a "Filtering · select to clear" line; note explains that counts cover every matching claim. Stage definitions exported as `CASELOAD_STAGES` for a mapping test.

**Verified, already correct, no code change:** a second click on the selected card clears the filter (`onStatusSelected` toggles); counts are per-status `totalCount` values for the current claim-number and date filters, so they cover the whole filtered dataset (no backend change needed); filter, stage and page-size changes reset to page 1; pagination uses the server's `totalCount`/`totalPages` and disables First/Previous and Next/Last at the ends.

**Mapping deviation flagged to the user:** the requested mapping lists Approved and PartiallyApproved for Awaiting settlement and does not mention **PartiallySettled**. The AI kept PartiallySettled in Awaiting settlement (a partly paid claim still has money outstanding, and leaving it out would make the stage counts not add up to the total); a test asserts every status belongs to exactly one stage.

**Validation (executed):**

| Check | Result |
|---|---|
| `npx ng test --watch=false --browsers=ChromeHeadless` | 57 of 57 passed (new: money pipe ×4, stage mapping, selected-card label, missing currency/names row and warning, card toggle-off, stage selection resets to page 1) |
| `npx tsc --noEmit` (app and spec configs) | No errors |
| `npx ng build` (production) | Succeeded, no warnings; initial 292.56 kB raw (82.72 kB transfer), caseload chunk 74.46 kB |
| Headless Chrome against the current API (7197, AI-started) | 1440 px: names, policy numbers and GBP/AUD/SGD/EUR/USD/INR amounts correct, all columns including View visible; selected Under review card with "Filtering · select to clear"; 1100 px page 2 of 10-per-page: table scrolls in its region, Next/Last disabled, "Showing 11–12 of 12" |
| Headless Chrome against the user's stale API (7097) | Warning "10 of 10 rows have no currency or names", "Not available" and "Currency unknown" in the cells, amounts without any currency symbol |

The first screenshot after the change showed the View column clipped at 1440 px (fixed column widths summed to more than the panel); fixed by letting the claimant and adjuster columns take the remaining width and re-checked. The AI's dev servers (4300, 4301) and API (7197) were stopped; the user's API on 7097 was left running. No backend files changed in this step, so the backend suite was not re-run (last result: 480 passed).

**Outcome:** Accepted; committed in `1c6d823`.

---

### 2026-12-13 — Investigation: names and currency still missing in the caseload

*In one line: I asked for the live response to be checked first; the AI's earlier "restart the API" advice had left out the rebuild.*

**Prompt (summary):** all claimant names, adjuster names, policy numbers and currency codes are still missing. Inspect the actual `GET /api/v1/claims` response first; if the fields are missing, trace through the response DTO, mapping, SQL joins, Dapper mapping and data; if present, fix the Angular bindings. Identify the authoritative currency source; report any needed schema change before making it. Make the warning neutral (no assumption that the API is outdated), use a dash instead of repeated "Not available", keep the layout.

**Investigation (all executed against real systems, read-only):**

| Step | Finding |
|---|---|
| Live response on `https://localhost:7097` | Items have 11 keys; `adjusterName`, `claimantName`, `policyNumber`, `currencyCode` are **absent**. |
| Process on 7097 | PID 27824, `src\ProtectYou.API\bin\Debug\net8.0\ProtectYou.API.exe`, started 02:26. Its `ProtectYou.Infrastructure.dll` and `ProtectYou.Application.dll` in `bin\Debug` were built at 02:17–02:18; `ClaimQueries.cs` was changed at 13:49. |
| Current source, built and run on 7197 | Same request returns all four fields with real values (`Priya Raman`, `Oliver Bennett`, `UK-MOT-2026-0001`, `GBP`; `AUD` for CLM-2026-0002). DTO (`ClaimListItem`), Dapper row (`DbClaimListItem`, aliases `AdjusterName`, `ClaimantName`, `PolicyNumber`, `CurrencyCode`), AutoMapper (by name) and the SQL joins are correct. |
| Database `localhost`/`ProtectYou` | All 12 claims join to a policy, adjuster and claimant with non-empty values; currencies GBP, AUD, EUR, USD, SGD, INR. `FK_Claim_Policy`, `FK_Claim_Adjuster_User`, `FK_Claim_ClaimedBy_User` exist. |
| Angular | `ClaimListItemDto` property names match the JSON exactly; the table binds them directly. With the current API the page renders all four (screenshot). |

**Root cause:** the API on 7097 is a process built before the list change and never rebuilt or restarted. The AI's own builds used `--artifacts-path` (because Visual Studio was locking `bin\Debug`), so they never refreshed the files that process loads, and the earlier advice "restart the API" did not say that it must also be rebuilt. No code defect; **no backend or schema change made.**

**Currency source:** `Policy.CurrencyCode` (`CHAR(3) NOT NULL`) via `Claim.PolicyId` (`NOT NULL` FK); claims have no currency column. It is reliable for the current data. Gap reported, **not implemented**: there is no `CHECK` constraint on its format (`sys.check_constraints` on `dbo.Policy` lists only coverage, end date and status). Proposed, pending the user's decision: a new numbered script adding `CK_Policy_CurrencyCode CHECK (CurrencyCode LIKE '[A-Z][A-Z][A-Z]' COLLATE Latin1_General_BIN)`, mirrored in the setup script, with a schema test.

**UI changes (AI):** the notice now reads "Some claim details are unavailable. N of M claims on this page have no claimant, adjuster, policy number or currency in the data received…" (no claim about API versions). Missing values show a muted dash with "Not available" / "Currency not available" for screen readers, instead of italic text in every cell. The page test was updated to assert the dashes and that the notice does not mention a version.

**Validation (executed):** `npx ng test --watch=false --browsers=ChromeHeadless`: 57 of 57 passed. `npx tsc --noEmit -p tsconfig.spec.json`: no errors. `npx ng build`: succeeded, no warnings. `dotnet build` of the API to the artifacts folder: 0 errors. Headless Chrome at 1440 px: against 7197 (current source) names, policy numbers and GBP/AUD amounts render; against the user's 7097 the dashes and neutral notice render. The AI's processes on 4300, 4301 and 7197 were stopped; the user's 7097 process was not touched.

**Outcome:** Accepted; committed in `1c6d823`. The fix on my side was to rebuild and restart the API.

---

### 2026-12-13 — Caseload table focused on identification and prioritisation

*In one line: I removed the Approved column from the caseload.*

**Prompt (summary):** keep claim number, claimant, policy, incident date, adjuster, status and claimed amount; keep estimated liability if the currency is reliable; remove the Approved column; detailed financials (estimated liability, repairer estimate, approved amount, total paid, remaining balance) belong on Claim Details; do not remove fields the details page needs; keep currency formatting; no redesign, no commit.

**Changes (AI):** removed the Approved header, cell and its `col` from the caseload table (template only); table minimum width 76rem → 70rem so the remaining columns keep their proportions. Estimated liability kept: the currency comes from `Policy.CurrencyCode` (`CHAR(3) NOT NULL` via a `NOT NULL` foreign key; verified in the previous step), and the `money` pipe still refuses to guess when a code is missing.

**Not changed, by design:** no backend change. The list API keeps `approvedAmount` (removing it would break the API contract for no gain). The claim-details endpoint and `ClaimDetailsDto` already carry estimated liability, repairer estimate, approved amount, settled (paid) amount and remaining amount, so nothing needs to move server-side. The Claim Details page itself is not built in this step (earlier instruction: no details yet), so "moving" these figures means they will be shown there when it is built.

**Validation (executed):** `npx ng test --watch=false --browsers=ChromeHeadless` 57 of 57 passed (the success test now asserts the exact column headers, that the estimated liability is shown in GBP and that the approved amount is not); `npx tsc --noEmit -p tsconfig.spec.json` no errors; `npx ng build` succeeded with no warnings. Headless Chrome at 1440 px against an AI-started API built from the current source (7197): nine columns, amounts in GBP/AUD/SGD/EUR/USD, View visible; the AI's processes were stopped afterwards.

**Outcome:** Accepted; committed in `1c6d823`.

---

### 2026-12-13 — One status-counts request instead of eight

*In one line: I noticed nine requests for one page load; one status-counts endpoint replaced eight of them.*

**Prompt (summary):** the user saw nine `claims` requests in the browser's Network tab for one page load and asked why, and how to fix it.

**Explanation (AI):** by design of the first caseload version. The overview cards needed a count per status and the API had no aggregate endpoint, so the frontend asked the list endpoint for one row per status (eight requests, each running two SQL queries) next to the list request. The AI proposed one aggregate endpoint; the user approved it.

**Changes (AI):**
- **Backend:** `GET /api/v1/claims/status-counts` with the list's filters except status and paging (`ClaimStatusCountQuery`). `ClaimListQueryValidator` gained a second `Validate` overload; both share one private filter-rules method, so the rules are not duplicated. `IClaimRepository.CountByStatusAsync` runs `ClaimQueries.CountClaimsByStatus` (`GROUP BY Status`) on the existing shared `WHERE` fragment; `CreateSearchParameters` was split so the filter parameters are built in one place. `ClaimService.GetStatusCountsAsync` zero-fills every defined status and returns the total. The claim-number trimming moved into a small shared helper. No schema change, no change to existing endpoints.
- **Frontend:** `ClaimService.getStatusCounts` makes one GET to `claims/status-counts` (new `ClaimStatusCountsDto` and `ClaimStatusCountQueryDto` in `models/claim/`) and maps it to the existing `ClaimStatusCounts` record, so no component changed. A status missing from the response counts as 0; an unknown status is ignored.
- **Test doubles:** `FakeClaimRepository` and the decorator in `ClaimWorkflowIntegrationTests` implement the new method.

**Validation (executed):**
- `dotnet build ProtectYou.sln --artifacts-path …`: 0 errors, the 3 existing warnings.
- `dotnet test`: Application 255, Infrastructure 201, API 42 passed, 0 failed (498 in total; 18 new: validator 3, service 6, parameter typing 1, SQL Server 3, API 5).
- Frontend: `ng test` 58 of 58 passed; `tsc --noEmit` (app and spec) clean; `ng build` succeeded.
- Against an AI-started API built from this code (7197) and the `localhost` demo data, read-only: `status-counts` returned 12 in total (2, 3, 1, 2, 1, 1, 1, 1), equal to the list's `totalCount`; `claimNumber=0001` returned 1; an inverted date range returned 400. Chrome's network log for one load of `/claims` showed exactly two API requests (the list and `status-counts`), and the screenshot showed the same counts on the cards. The AI's processes were stopped afterwards.

**Outcome:** Accepted; committed in `1c6d823`.

---

### 2026-12-13 — Claim details page (second frontend feature)

*In one line: Read-only claim details page.*

**Prompt (summary):** build `/claims/:claimId` from `GET /api/v1/claims/{claimId}`: claim overview (number, status, claim type, incident date, description, date opened), people and policy (claimant, adjuster, policy, repairer if available), financial summary (claimed, estimated liability, repairer estimate, approved, total paid, remaining balance) in the correct currency, a chronological history timeline, read-only documents; loading, not-found and error-with-retry states; Back to Claims; no backend changes unless blocked; no mock data; no financial actions, uploads or repairer communication; do not redesign the caseload; no commit.

**Inspection (AI, against the real API on an AI-started process, read-only):** the response matched the frontend `ClaimDetailsDto`. Findings that shaped the page:
- Timestamps come without an offset (`"actionTakenOn": "2026-11-24T14:30:00"`) although the database stores UTC; displayed as-is they would be 5½ hours off in the user's time zone.
- History actors and document uploaders are user IDs only. In the demo data the uploaders `E0000000-…` are partner repairers (`UserType` 3), whose names the API does not return.
- There is no claim type anywhere in the schema, and no claim-to-repairer link.
- A missing claim returns `404` with `code: ClaimNotFound`; a malformed ID returns `400` (model binding).

**Decisions (AI):** none of these is a blocker for a read-only page, so the backend was not changed. Claim type and repairer details are left out rather than inferred (for example from the policy name), and reported as data-model gaps. Offset-less timestamps are read as UTC by a new `apiTimestamp` pipe. Other users are shown as "Other user (ID prefix)". `400` and `404` both show "Claim not found". History is shown oldest first, as the prompt asked ("chronological"), while the API returns newest first.

**Review:** I accepted these when I committed `4d77765`. Oldest-first history was changed to newest first later ([Claim details refinements](#2026-12-13--claim-details-refinements-alignment-payment-form-defaults-newest-first-history)).

**Changes (AI):**
- `components/claims/claim-details-page/` (page, template, styles, tests) and `components/claims/claim-history-timeline/` (timeline with a pure `buildClaimTimeline` function, tests).
- `pipes/api-timestamp.pipe.ts` (+ spec); `models/claim/claim-participants.model.ts` (`describeClaimUser`); `models/claim/claim-timeline-entry.model.ts`.
- `models/common/load-state.model.ts` gained a `toLoadState()` operator; the caseload page now uses it instead of its private copy (same behaviour; its tests pass unchanged).
- Route `claims/:claimId` (lazy) and a route test. The caseload itself was not changed apart from that operator.

**Validation (executed):**
- `npx ng test --watch=false --browsers=ChromeHeadless`: 77 of 77 passed (19 new: page 7, `formatFileSize` 1, timeline 6, `apiTimestamp` 4, route 1). One new test first failed because it created two router test harnesses in one test; it was split into two tests.
- `npx tsc --noEmit -p tsconfig.app.json` and `-p tsconfig.spec.json`: no errors.
- `npx ng build`: first run warned that the page stylesheet was 49 bytes over the 4 kB component budget; duplicated rules were merged and the build then had no warnings. The details page loads as its own 24 kB chunk.
- Headless Chrome against an AI-started API built from the current source (7197) and the `localhost` demo data, read-only: CLM-2026-0010 at 1440 px (AUD amounts, two payments with one pending, three status changes oldest first, 16:00 UTC shown as 21:30 IST, a repairer-uploaded document as "Other user (e0000000)"); CLM-2026-0003 at about 500 px (single column, EUR); an unknown ID showed "Claim not found". The first screenshot showed an empty cell in the six-figure financial grid; it was changed to a fixed three columns (two on small screens) and re-checked. The AI's processes were stopped afterwards.

**Not changed:** no backend code, no caseload layout.

**Outcome:** Accepted; committed in `4d77765`.

---

### 2026-12-13 — Claim details workflow actions (status, assessment, approval)

*In one line: Status, assessment and approval actions on claim details.*

**Prompt (summary):** add workflow actions to claim details without a generic edit icon on every section: Update Status in the overview (existing status endpoint, backend transitions, no approval or settlement statuses); Edit Assessment with a pencil icon (modal or inline, liability and repairer estimate, validation, API errors); Approve / Partially Approve when eligible, with a confirmation before submitting; claimant, policy and history stay read-only; actions only when the state permits; backend validation is the source of truth; refresh after success; loading, success and error states; tests; README and journal; report missing backend functionality instead of inventing endpoints; no commit.

**Inspection (AI):** read the three request/response contracts and their validators and rules in the backend. The status endpoint accepts UnderReview, PendingInformation and Rejected (matrix: Submitted → UnderReview; UnderReview → PendingInformation or Rejected; PendingInformation → UnderReview), with an optional 500-character reason. Assessment is allowed in UnderReview and PendingInformation; amounts are not negative with at most two decimals, and the liability may not fall below an approved amount. Approval needs UnderReview and a liability above 0; the amount must be above 0 and at most both the liability and the claimed amount; equal to the liability gives Approved, otherwise PartiallyApproved. All three endpoints and their `ClaimService` methods already existed, so **no backend change and no missing endpoint**.

**Decisions (AI):**
- One shared native-`<dialog>` component for all actions rather than inline forms, so the read-only layout stays as it was.
- "Approve in full" and "Partially approve" are two buttons with one dialog. Full approval is hidden when the liability exceeds the claimed amount, because the API would reject it.
- Client-side rules mirror the backend only to choose buttons and give immediate feedback; the API's answer is always shown and final.
- After a success, the claim is refreshed in place (the refresh skips the loading state) instead of re-rendering the skeleton.
- A concurrency conflict offers "Reload claim" rather than retrying automatically.
- Stylesheet budget: the page grew past the 4 kB component budget, so the success message became `app-page-notice` and the payments table became `app-claim-payments-table` (both shared or focused components) instead of raising the budget.

**Review:** I accepted these when I committed `4d77765`.

**Changes (AI):**
- **New:**
  - `components/shared/action-dialog`, `components/shared/page-notice`
  - `components/claims/claim-status-action`, `claim-assessment-action`, `claim-approval-action`, `claim-payments-table`
  - `models/claim/claim-workflow.model.ts`, `fieldErrorsFor` in `models/common/api-error.model.ts`
  - `src/testing/claim-test-data.ts` (shared test data)
- **Changed:** claim details page (wiring, refresh in place, notice, hints), global form primitives in `styles.scss` (prefixed `form-` so they cannot clash with component class names).

**Validation (executed):**
- `ng test`: 103 of 103 passed (26 new: workflow model 4, `fieldErrorsFor` 1, dialog 2, status action 7, assessment action 4, approval action 6, page actions 2). Two problems in the AI's own new tests were fixed:
  - Availability checks counted the dialog's hidden buttons, so they now look only at the trigger buttons.
  - The dialog-close test first waited one `setTimeout` for the browser's asynchronous `close` event and failed once in three runs; it now awaits the event itself. Four consecutive runs then passed 103 of 103.
- `tsc --noEmit` (app and spec): no errors. `ng build`: no warnings after the extractions above.
- **Real API, end to end:** headless Chrome driven over the DevTools protocol, against an AI-started API on 7197 connected to a throwaway LocalDB copy of the demo data (`ProtectYou_UiVerify`, created from the setup script and dropped afterwards; the user's `ProtectYou` database was not touched).
  - CLM-2026-0005 (SGD): the negative liability was blocked; 3,000/3,050 was saved and refreshed; partial approval of 2,800 went through the confirmation step and ended PartiallyApproved; then no actions were offered and history showed all five entries.
  - CLM-2026-0001: Submitted offered only Under review and moved there.
  - CLM-2026-0006: a status change from another client made the page stale; submitting showed the API's conflict message, and "Reload claim" refreshed it with a warning.
  - The first two runs failed because of the AI's driver script, not the app: fixed waits on a cold API, then a search for "SGD 3,050.00" with a normal space where the formatter uses a non-breaking space. The screenshots also showed unstyled radio buttons and confirmation list; both were styled and re-checked.

**Outcome:** Accepted; committed in `4d77765`.

---

### 2026-12-13 — Payments on claim details (record payment, payment status)

*In one line: Recording payments and changing their status on claim details.*

**Prompt (summary):** on claim details, show a payment summary (approved amount, total completed payments, remaining balance) and a payment history table (reference, amount, date, status) from the existing payment listing endpoint; add "Record payment" (amount, optional reference, Pending/Completed/Failed) with validation and confirmation; let Pending payments become Completed or Failed through the existing status endpoint, with terminal statuses fixed. No payments before approval, no completed total above the approved amount, pending and failed not counted, refresh after each success, and never work out the settlement status in the frontend. Add tests, update the README and journal, run the tests and build, do not commit. Change the backend only for a real blocker.

**Inspection (AI):** read `ClaimsController`, `ClaimPaymentService`, the two payment validators, `ClaimFinancialRules`, `PaymentStatusTransitions` and `ClaimErrors`.
- Payments are accepted on Approved, PartiallyApproved and PartiallySettled claims with an approved amount. Only a Completed payment is checked against the approved amount; Pending and Failed are not limited.
- A pending payment can become Completed (same checks, made at that moment) or Failed (always allowed); Completed and Failed are final.
- Both requests carry the claim's `rowVersion`. Every payment write also updates the claim row, so its `rowVersion` changes even when its status does not.
- Recording takes an optional `Idempotency-Key`; a replay returns the original result with `replayed: true`.
- The frontend `PaymentService` and its DTOs already matched these contracts. No backend blocker, so no backend change.

**Decisions (AI):**
- **Separate Payments section**, below the financial summary, loading the listing endpoint as asked. It reloads whenever the claim's `rowVersion` changes, so one mechanism (the page's existing refresh after an action) refreshes the claim, the financial summary and the payments. The financial summary keeps its total paid and remaining balance, which the previous request asked for, so those two figures now appear in both sections.
- **Disabled, not hidden**, as asked: "Record payment" is disabled with the reason shown (not approved yet, rejected, settled); a disabled "Mark completed" gives its reason in a tooltip. This differs from the earlier actions, which are hidden when not allowed.
- **Payment status must be chosen explicitly** (no default), because recording a payment as Completed by accident cannot be undone.
- **Form check for the balance:** a Completed amount above the remaining balance is stopped in the form, using the remaining balance from the same claim snapshot as the `rowVersion` that is sent; the API still decides.
- **One idempotency key per distinct payment**, reused when the same payment is confirmed again and replaced when its values change. A new key on every confirm would allow a duplicate after a lost response; one key per dialog would be rejected by the API as reused with a different payload after an edit.
- **The status-change dialog doubles as the confirmation** (the payment's details, its effect and an explicit "Mark completed" / "Mark failed"); recording a payment has a separate review step.
- **Messages quote the API's resulting claim status**; no settlement status is calculated in the frontend.
- **Shared dialog styles:** the radio-choice and confirmation-summary styles moved from the status and approval components into `styles.scss`, since three dialogs now use them; those two component stylesheets were deleted.

**Review:** I accepted these when I committed `9e6083b`. The "no default payment status" decision was replaced by a Pending default ([Claim details refinements](#2026-12-13--claim-details-refinements-alignment-payment-form-defaults-newest-first-history)).

**Changes (AI):**
- **New:** `components/claims/claim-payments-panel`, `claim-record-payment-action`, `claim-payment-status-action`; `models/payment/payment-workflow.model.ts`.
- **Changed:**
  - `claim-payments-table`: rows from the listing endpoint, newest first; status badges; per-row actions on pending rows; "Final" on the others.
  - Claim details page: payments moved out of the financial summary into the new section.
  - `styles.scss`, as above.

**Validation (executed):**
- `npx ng test --watch=false --browsers=ChromeHeadless`: 125 of 125 passed, in three consecutive runs and again after the last template fix. 22 tests are new:
  - payment rules: 5;
  - record payment: 8, covering success with the idempotency header, pending and failed, invalid amounts, the balance check, the API's `PaymentLimitExceeded`, disabled before approval, rejected or settled, key reuse after a network error, and conflict with reload;
  - payments section: 8, covering loading, totals and order, the empty state, error and retry, final statuses, disabled completion, Pending → Completed, Pending → Failed with the API's refusal, and reload on a new `rowVersion`;
  - page: 1, recording a payment refreshes the claim, the financial summary and the payments.

  Five existing page tests were updated: payments moved to the new section, and buttons are now counted only when enabled.
- Two failures in the AI's own new tests were fixed. Totals were read as concatenated text, missing the space between label and value. A first attempt at that fix did nothing, because the AI's edit script read the file in the Windows default encoding and did not match the `€`.
- `tsc --noEmit` (app and spec): no errors. `npx ng build`: no warnings; the details page chunk is 73.6 kB.
- **Real API, end to end:** headless Chrome over the DevTools protocol, against an AI-started API on 7197 connected to a throwaway LocalDB copy of the demo data (`ProtectYou_UiVerify`, dropped afterwards; the user's `ProtectYou` database was not touched).
  - CLM-2026-0005 and CLM-2026-0012: "Record payment" was disabled, with "Payments can be recorded once the claim has been approved." and "Payments cannot be recorded against a rejected claim."
  - CLM-2026-0007 (GBP, 5,400 approved, nothing paid):
    - The empty state showed.
    - 0 and a Completed 6,000 were stopped in the form.
    - A Pending 1,000 went through the confirmation and was not counted; the status stayed Approved.
    - A Completed 2,000 moved the claim to Partially settled. Totals were 2,000 and 3,400, and the financial summary matched.
    - Marking the pending 1,000 completed gave totals of 3,000 and 2,400; both rows became "Final".
  - CLM-2026-0010 (AUD): completing the pending 3,000 settled the claim. "Record payment" was then disabled ("paid in full") and no row had actions.
  - CLM-2026-0009 (USD): the pending 5,000 was marked failed with a reason; the totals were unchanged.
  - CLM-2026-0009, stale: another client recorded a payment first, so confirming showed the API's conflict message; "Reload claim" brought in the other payment.
  - Screenshots showed the actions cell's border out of line, because the cell had `display: flex`, and "Final" left-aligned because of a scoped-style specificity clash. Both were fixed and re-checked.
  - The row buttons' accessible names were changed to start with their visible text ("Mark completed: payment of $100.00").
  - At about 500 px the table scrolls inside its section.
- **Seen, not changed:** CLM-2026-0009 is seeded PartiallyApproved with 10,000 already paid, so the other client's pending payment recalculated it to PartiallySettled. The backend is correct; the demo data is inconsistent. Recorded as a known limitation.

**Not changed:** no backend code, no caseload, no seed data.

**Outcome:** Accepted; committed in `9e6083b`.

---

### 2026-12-13 — Claim details refinements: alignment, payment form defaults, newest-first history

*In one line: I sent screenshots of spacing problems and asked for form defaults and newest-first history.*

**Prompt (summary):** fix the alignment, shown in two screenshots: "Approve in full" and "Partially approve" touching, and the Record payment hint running into the Amount label. Prefill the payment amount and set the payment status to Pending. Validate that the amount does not exceed the approved amount. Show the audit history newest first.

**Decisions and changes (AI):**
- **Alignment:**
  - The two approval buttons share one component host, which had no gap; the host is now an inline flex row with the same gap as the section's other actions.
  - The introductory hint at the top of every dialog form had no bottom margin, which also affected the status, assessment and approval dialogs; one global rule (`form > .form-hint:first-child`) fixes all of them.
  - The confirmation summary gained a bottom margin, because in the payment-status dialog the next label touched it.
- **Prefill:** the amount starts at the remaining approved balance (empty if nothing remains) and the status at Pending. This replaces the previous entry's decision to require an explicit status choice. Pending is the safe default: it counts towards nothing until it is marked completed.
- **Approved-amount validation:** any payment, whatever its status, above the approved amount is stopped in the form ("The payment amount cannot exceed the approved amount of …"). The existing check that a Completed payment stays within the remaining balance is kept. The backend limits only the completed total, so for pending and failed payments this is a frontend-only rule; it was not added to the API (no backend change was asked for). Recorded in the README.
- **History:** `buildClaimTimeline` now sorts newest first and keeps the API's order for equal timestamps; unreadable times still go last. The timeline note says "Newest first".

**Review:** I accepted these when I committed `9e6083b`. The frontend-only approved-amount rule was then moved into the API as well ([Approved-amount limit enforced by the API for every payment](#2026-12-13--approved-amount-limit-enforced-by-the-api-for-every-payment)).

**Validation (executed):**
- `npx ng test --watch=false --browsers=ChromeHeadless`: 127 of 127 passed, three consecutive runs.
  - New: the prefill test, and an approved-amount test covering pending, failed and completed above the limit, with the limit itself allowed.
  - Changed:
    - one record-payment test's pending amount, from 9,000 to 5,500, because 9,000 is now correctly blocked by the 6,000 approval;
    - the missing-status check, removed now that the status is prefilled;
    - three timeline tests, for the new order.
  - One of the timeline tests failed on the first run because it destructured entries in the old order; it was fixed.
- `tsc --noEmit` (app and spec): no errors. `npx ng build`: no warnings.
- **Headless Chrome**, against an AI-started API connected to a throwaway LocalDB copy of the demo data (dropped afterwards):
  - CLM-2026-0003: the approval buttons are 8 px apart, and the history note reads "Newest first".
  - CLM-2026-0007: the Record payment dialog opened with 5400 and Pending, and showed the hint spacing.
  - 5,400.01 showed the approved-amount error; 5,400 as Pending reached the confirmation.
  - CLM-2026-0010: the payment-status dialog's summary and fields were spaced.

**Outcome:** Accepted; committed in `9e6083b`.

---

### 2026-12-13 — Approved-amount limit enforced by the API for every payment

*In one line: I said yes to enforcing the approved-amount limit in the API, not only the form.*

**Prompt (summary):** the user answered "yes" to the AI's question whether the backend should also enforce the new rule that no payment may exceed the approved amount, so that it no longer holds only in the workbench screen.

**Decisions (AI):**
- **Where the check runs:** in `ClaimPaymentService.RecordInTransactionAsync`, after the payable-status check and inside the transaction that holds the claim lock. The approved amount comes from the claim, so the request validator cannot check it.
- **Error:** the existing `409 PaymentLimitExceeded` code, with a new message, `ClaimErrors.PaymentAboveApprovedAmount`. No new code means no contract change for clients, and the frontend already handles this one.
- **Scope:** it applies to every payment status. The completed-total check stays as it was. Completing a pending payment needed no change, because the completed-total check already covers it.
- **No schema change.**

**Review:** I accepted these when I committed `9e6083b`.

**Changes (AI):**
- `ClaimErrors.PaymentAboveApprovedAmount` and the check in `ClaimPaymentService`.
- Integration tests:
  - `PendingPayment_AboveTheRemainingAmount_IsAccepted…` used a pending 5,000 against a 2,000 approval, which is now correctly rejected. It now records a pending 2,000 when 500 remains, so it still proves that pending payments are not limited by the remaining balance.
  - New: a payment of 2,000.01 against a 2,000 approval returns `409 PaymentLimitExceeded` and writes nothing, for Pending, Failed and Completed (3 cases). A pending or failed payment equal to the approved amount is accepted (2 cases).
- The frontend comment, the README (payment rules, lifecycle, error table, Payments on claim details) and the previous journal entry's statement that the API does not enforce the rule are superseded by this entry.

**Validation (executed):**
- `dotnet build ProtectYou.sln`: 0 errors, the 3 existing warnings.
- `dotnet test ProtectYou.sln`: Application 255, Infrastructure 206 (5 new), API 42 — 503 passed, 0 failed. Integration tests ran against throwaway LocalDB databases, and none were left behind.
- Not run against the user's `ProtectYou` database.

**Outcome:** Accepted; committed in `9e6083b`.

---

### 2026-12-13 — Settled badge in dark green

*In one line: I asked for a dark green Settled badge.*

**Prompt (summary):** make the Settled status badge green, dark green if possible.

**Change (AI):** `claim-status-badge` gains a `settled` tone: solid dark green (`#17603a`) with white text. White on that green is about 7:1, above WCAG AA. Settled previously shared the grey `closed` tone. Making it a solid fill rather than another light green keeps it distinct from Approved and PartiallyApproved, which stay light green. `closed` remains the fallback for an unknown status. The badge is shared, so the caseload table and claim details both change. The caseload's stage cards have their own styles and were not changed.

**Validation (executed):** `npx ng test`: 128 of 128 passed (1 new, Settled → `settled` tone). `npx ng build`: no warnings. All seven tones were rendered side by side in headless Chrome and checked by eye.

**Outcome:** Accepted; committed in `9e6083b`.

---

### 2026-12-13 — Document management (basic), end to end

*In one line: Document upload, list and download, end to end.*

**Prompt (summary):** implement upload, list and download of claim documents end to end: `POST`/`GET /api/v1/claims/{claimId}/documents` and `GET …/documents/{documentId}/download`; a storage abstraction in Application with a local-disk implementation in Infrastructure; files outside anything served, under a configurable directory, with GUID names, never overwritten, paths never exposed; 10 MB limit, PDF/JPG/JPEG/PNG only, signature checked as well as extension and MIME type; file cleaned up if the insert fails, no row if the write fails; downloads checked against both IDs; a Documents section on claim details; tests; README and journal. No delete or edit, no commit.

**Inspected first (AI):** the existing `Document` table (script 006: `FileName`, `StoredFileName`, `ContentType`, `FileSize`, `StoragePath NOT NULL`, `UploadedBy`), the Core entity, `IDocumentRepository` (get by ID, list by claim, create), `ClaimDocumentItem` (already in the details response, without paths), the error mapping and the test fixtures. The table and repository were reused unchanged: no schema change.

**Decisions (AI):**
- **Storage key, not a path:** `Document.StoragePath` holds a relative key `{claimId:N}/{guid:N}{ext}` under `DocumentStorage:RootPath`. Moving the root never invalidates rows, and the key is resolved and checked to stay inside the root before any read or delete. Default root when unset: `%LOCALAPPDATA%\ProtectYou\Documents` (outside the repo and the API's content root).
- **Ordering of checks:** cheap request checks (validator) → acting adjuster → claim exists → signature (reads 8 bytes, rewinds) → write file → insert row. A missing claim or a forged file never touches the disk.
- **Consistency without a distributed transaction:** write first, insert second; on insert failure delete the file (with `CancellationToken.None`) and rethrow so the global handler answers. A process crash between the two can leave an unreferenced file; recorded as a limitation rather than adding a cleanup job.
- **Same 404 for another claim's document** as for an unknown one (`DocumentNotFound`), so IDs cannot be probed across claims; `DocumentFileMissing` for metadata without a file (all demo-data documents).
- **Canonical content type:** the stored and served type comes from the extension, not the client; downloads add `X-Content-Type-Options: nosniff` and `Content-Disposition: attachment`.
- **Error key `file`:** the first API run showed `errors.File` for a missing file but `errors.file` once the form field had bound, because MVC's model state merges keys case-insensitively into the bound parameter's name. The validator now uses `file` (the form field name) so the key is the same in both cases.
- **Request limits:** `[RequestSizeLimit]`/`[RequestFormLimits]` at 11 MB so a 10 MB file plus multipart framing reaches the service, which gives the precise `400`.
- **Frontend:** a new `claim-documents-panel` replaces the read-only list. It loads its own list (`GET …/documents`) and reloads after an upload. Client checks (extension, 1 byte–10 MB) only give early feedback. Upload progress comes from `HttpClient` events via a new `ApiService.postWithProgress`; downloads use a new `ApiService.getBlob`. Because a failed `Blob` request carries its ProblemDetails as a `Blob`, the error interceptor now reads such bodies as JSON so `code` is preserved (otherwise `DocumentFileMissing` would be lost). `formatFileSize` and the content-type labels moved from the details page to `models/document/document-file.model.ts`.

**Review:** I accepted these when I committed `19c9a27`.

**Human decisions:** the scope and constraints in the prompt (no deletion or editing, configurable storage outside served folders, 10 MB, the four types, signature checks).

**Validation (executed):**
- `dotnet build ProtectYou.sln --artifacts-path $TEMP/protectyou-artifacts`: 0 errors, the 3 existing warnings.
- `dotnet test … --no-build`: Application **283 passed**; Infrastructure **233 passed**; API **47 passed** (all 0 failed) in the final runs. In the first full run, the known history tie-break test `Details_ReturnClaimAndRelatedData_OnlyForTheRequestedClaim` failed once (unrelated to documents; see Known Limitations) and passed in the following run.
- New backend tests: rules and validator (Application); `LocalDocumentStorage` in a temp directory (no overwrite, partial-write cleanup, escaping keys); SQL Server integration tests for upload, forged content, PNG named `.jpg`, unsupported extension, empty, over 10 MB, missing claim, non-adjuster, insert failure deletes the file (a real FK violation), storage failure leaves no row, list newest first and scoped to the claim, download bytes, wrong-claim download, file missing; API tests for the response shapes, `Location`, download headers, forged content, no file, missing claim and wrong-claim download. Temporary storage directories are deleted after each test.
- `npx ng test --watch=false --browsers=ChromeHeadless`: **148 of 148 passed** (20 new). `tsc --noEmit` (app and spec): clean. `npx ng build`: no warnings.
- End to end in headless Chrome against the API (port 7197) on a throwaway LocalDB copy of the demo data (`ProtectYou_UiVerify`, dropped afterwards) and a scratch storage folder (deleted afterwards): the seed document's download showed the file-missing message; a `.png` containing GIF bytes passed the browser check and was refused by the API with the signature message; a real PDF uploaded, the list refreshed with it first, the stored file had a GUID name in the claim's folder; the download returned the same bytes with `attachment`, the original name and `nosniff`; the same document through another claim's URL returned `404 DocumentNotFound`; the Download button saved it under its original name. Checked by eye at 1280 px and about 480 px wide. The user's `ProtectYou` database and storage folder were not used.

**Outcome:** Accepted; committed in `19c9a27`.

---

### 2026-12-13 — Rubric gap fixes, Phase 1: documentation accuracy

*In one line: Stale documentation removed and a one-screen README summary added.*

**Prompt (summary):** a review against the assessment rubric found stale and contradictory documentation. Phase 1 (no code changes): remove every out-of-date "Planned", "not built", "placeholder" and "no frontend" statement from the README and the journal's current position; add a one-screen summary at the top of the README (what it is, how to run locally, key design decisions linked to ADRs, known gaps ranked for an adjuster, ranked next steps); turn the Final Reflection into a draft with facts from the journal and `[YOUR JUDGEMENT: …]` placeholders, not written in the author's voice. Later phases: ADRs, an exposure summary, repo hygiene and Docker.

**What the AI did:**
- README: new Summary section at the top; the old status note removed (the summary replaces it). Technology tables, solution layout, frontend structure (now lists both pages, all components, `DocumentService` and every pipe), "Planned Functional Modules" replaced by a Functional Modules table with Built / Not built per module and the backend and frontend pieces, the multi-market design marked as not built, "Planned contract" renamed API conventions, the i18n note corrected (there is no market configuration), the setup script's schema range corrected to 001–010, the Known Limitations placeholder removed together with bullets the summary now covers (claim type, adjuster filter, fixed sort), and one assumption (market-scoped caseloads) marked as not built.
- Journal: current position, the frontend row of the technology table and the multi-market line brought up to date. Section 8 rewritten as a draft: facts gathered under each topic, with judgement placeholders.
- The ADR links in the summary point at `docs/adr/0001…0007`, which Phase 2 creates; until then they were broken links (fixed by Phase 2).
- The ranking of known gaps and next steps, and the one-line reasons, are the AI's proposal for the author to confirm.

**What the author changed or rejected:** no change is recorded. I committed the four phases together in `ccc2d79`.

**Verification:** documentation only; no build or tests were needed. A search of the README for "planned", "not built", "not started", "placeholder", "no frontend", "scaffold" and "not yet" was re-run after the edits; the remaining hits are accurate (modules marked Not built, the history tie-break fix not yet done, the `/health` failure path not yet observed).

**Outcome:** Accepted; committed in `ccc2d79`.

---

### 2026-12-13 — Rubric gap fixes, Phase 2: Architecture Decision Records

*In one line: Seven ADRs from the recorded reasoning, with gaps marked [TO CONFIRM].*

**Prompt (summary):** create `docs/adr/` with short ADRs (Context, Decision, Alternatives considered, Consequences; each under one page), numbered 0001–0007: modular monolith, Dapper, SQL Server, Angular 19, optimistic concurrency and payment idempotency, the error contract, and synchronous versus asynchronous operations. Take the reasoning from the README and the journal; do not invent rationale; mark unsourced sections "[TO CONFIRM]"; link each from the README summary.

**What the AI did:**
- Wrote the seven ADRs and an index (`docs/adr/README.md`), each ending with the sources it was taken from (README sections, journal entries, standards sections). Each is between about 200 and 340 words.
- Marked **[TO CONFIRM]** where no source records the reasoning: a single unlayered project as an alternative (0001) and whether any later split is foreseen; PostgreSQL as an alternative (0003: the README gives reasons for SQL Server but never compares); any React comparison beyond the README's one-line trade-off (0004); exceptions for expected outcomes as an alternative (0006); and, in 0007, which operations would become asynchronous and the preferred mechanism. Those are inferred from the scope and the limitations (email/SMS out of scope, no repairer messaging, no virus scanning), not recorded decisions.
- README: the summary's design decisions already linked the ADR files; added a link to the index and `docs/adr/` to the solution layout.

**What the author changed or rejected:** no change is recorded. I committed the four phases together in `ccc2d79`.

**Verification:** documentation only. Checked that the seven file names match the links in the README summary.

**Outcome:** Accepted; committed in `ccc2d79`.

The [TO CONFIRM] points were completed by me on 2026-12-14; see the ADRs.

---

### 2026-12-13 — Rubric gap fixes, Phase 3: outstanding liability exposure

*In one line: Exposure per currency: endpoint and caseload table.*

**Prompt (summary):** the brief asks "What does the system need to know about outstanding liability exposure?". Add `GET /api/v1/claims/exposure-summary` with the same filters as `status-counts`, grouped by `Policy.CurrencyCode` and never adding currencies together. Per currency: `openClaimCount`, `totalEstimatedLiability` for open claims (every status except Settled and Rejected), and `approvedUnpaidAmount` (approved amount minus completed payments, for Approved, PartiallyApproved and PartiallySettled claims). One SQL query, layered like status-counts, with unit, SQL integration and API tests. Frontend: a typed DTO, a `ClaimService` method and an exposure card on the caseload with its own loading, error and empty states, refetching only when the status-counts filters change.

**What the AI did:**
- **Backend:** `ClaimExposureSummary` / `CurrencyExposure` DTOs; `IClaimRepository.GetExposureByCurrencyAsync`; `ClaimQueries.ExposureByCurrency` (open claims filtered from `dbo.Claim` with the shared filter fragment, joined to `dbo.Policy`, completed payments summed per claim with `OUTER APPLY`, `GROUP BY CurrencyCode`, `OPTION (RECOMPILE)`); `ClaimService.GetExposureSummaryAsync`; `[HttpGet("exposure-summary")]`. The status and payment-status values are typed parameters from the enums.
- **Reuse instead of duplication:** the endpoint takes the existing `ClaimStatusCountQuery` and its validator (its doc comment now names both endpoints), and the service's filter-to-criteria code is shared by both summaries (`ToSummaryCriteria`). No schema change: `IX_ClaimPayment_ClaimId` already includes `PaymentStatus` and `Amount`.
- **Frontend:** `ClaimExposureSummaryDto` / `CurrencyExposureDto`, `ClaimService.getExposureSummary`, a new `claim-caseload-exposure` component (a table, one row per currency, amounts through the `money` pipe), and the caseload page now derives one `summaryFilters$` stream used by both the counts and the exposure, with a separate retry for each.
- **Docs:** README API table, an endpoint section with the demo-data response, the caseload table and design decisions, Functional Modules (now Built), the summary's ranked gaps and next steps (exposure removed from both and the remaining items renumbered), a Known Limitation (per currency only, no exchange rates, three separate requests), and a `.http` example.
- **Decision recorded for the author:** in the demo data an UnderReview claim can carry an approved amount (seeded before the approval endpoint existed). Following the prompt's status list, it counts 0 towards approved-unpaid.

**What the author changed or rejected:** no change is recorded. I committed the four phases together in `ccc2d79`.

**Verification:**

| Check | Result |
|---|---|
| Backend build | 0 errors, the same 3 warnings as before |
| Backend tests | Application 288, Infrastructure 237, API 52: **577 passed**, 0 failed (14 new: 5 service, 1 parameter, 3 SQL Server integration, 5 API) |
| Frontend type-check (`tsc` app and spec) and production build | Clean, no warnings |
| Frontend tests | **154 of 154 passed** (6 new: 1 service, 4 component, 1 page; existing page tests now also check the exposure is not re-requested on paging or a list retry) |
| Real data | The setup script was run into a throwaway LocalDB database. The current API build, run against it, returned per-currency figures that matched a direct SQL read of every claim and payment (AUD 2 / 23,000 / 3,000; EUR 1 / 7,000 / 0; GBP 2 / 9,200 / 5,400; INR 1 / 160,000 / 0; SGD 2 / 14,900 / 0; USD 2 / 62,000 / 20,000). A claim-number filter narrowed it to one GBP claim, and a reversed date range returned `400`. Headless Chrome screenshots of the caseload at 1440 px and 520 px showed the card with each currency's own symbol. The API, dev server and throwaway database were then stopped and dropped. The user's `ProtectYou` database was not used. |

**Outcome:** Accepted; committed in `ccc2d79`.

---

### 2026-12-13 — Rubric gap fixes, Phase 4: repo hygiene and running on any machine

*In one line: Template folder removed; Docker setup added but not run.*

**Prompt (summary):** delete the top-level `ProtectYou/` template folder after confirming nothing references it; add `docker-compose.yml` with SQL Server 2022, the SA password in a git-ignored `.env` with a committed `.env.example`; document running the setup script against the container, the SQL-login connection string through `ConnectionStrings__DefaultConnection` (never in `appsettings*.json`), `PROTECTYOU_TEST_SQLSERVER` for the integration tests, and honestly that the image is x64-only (Rosetta on Apple Silicon); give macOS and Linux a working run path while keeping the Windows/LocalDB one; run every build and test possible.

**What the AI did:**
- Confirmed `ProtectYou.sln` lists only the `src/` and `tests/` projects and that nothing else references the template (only historical journal text mentions it), then removed `ProtectYou/` (`git rm`, staged as deletions, not committed).
- `docker-compose.yml`: `sqlserver` (`mcr.microsoft.com/mssql/server:2022-latest`, `platform: linux/amd64`, Developer edition, a named volume, a `sqlcmd` health check) and a one-shot `setup` service that waits for the health check and runs `database/setup/ProtectYou_Setup.sql` with the image's own `sqlcmd`. The password comes only from `.env` (`${MSSQL_SA_PASSWORD:?…}` fails fast if missing). The host port defaults to **14333**, not 1433, because the author's machine already has a SQL Server default instance on 1433.
- `.env.example` with a placeholder password; `.env` was already in `.gitignore` (checked with `git check-ignore`).
- README: a macOS/Linux block in the summary's run instructions, a new "macOS and Linux: SQL Server in Docker" setup section (compose, re-running setup, manual `sqlcmd` alternative, connection-string and test environment variables, the dev-certificate note for the `https` profile, Apple Silicon), updated prerequisites, design-decision bullet, LocalDB trade-off, solution layout and Known Limitations; the line about the template folder removed. ADR 0003's Windows-only consequence updated.

**What the author changed or rejected:** no change is recorded. I committed the four phases together in `ccc2d79`.

**Verification:**

| Check | Result |
|---|---|
| Docker | **Not run.** Docker is not installed on this machine, so `docker compose up`, the health check and the setup service are unverified. The compose file was parsed as valid YAML (with the `js-yaml` already in the frontend's `node_modules`); the setup script contains no Windows paths. Not tried on macOS, Linux or Apple Silicon. |
| Backend build | 0 errors, 0 warnings |
| Backend tests (LocalDB) | Application 288/288, API 52/52. Infrastructure: 235/237 on the first run, 236/237 on the second, **237/237** on the third. The failures were `Details_ReturnClaimAndRelatedData_OnlyForTheRequestedClaim` (history) and `PaymentHistory_IsNewestFirst_AndCountsOnlyCompletedPayments` (payments): both order rows written in quick succession by timestamp, and when two share a timestamp the tie-break is a random ID. This is the known ordering limitation, not caused by this phase (no C# code changed). |
| Frontend | `tsc` app and spec clean; production build clean; **154/154** tests passed |

**Outcome:** Accepted; committed in `ccc2d79`.

---

### 2026-12-14 — Refactor, Step 1: ClaimsController split by resource

*In one line: The 14-endpoint controller split into claims, payments and documents controllers with one shared error mapping; no contract change.*

**Prompt (summary):** split `ClaimsController` by resource to match the services: claims (list, status counts, exposure, details, status, assessment, approval, history), payments (record, list, payment status) and documents (upload, list, download). Keep every route identical, move the `ToErrorResult` / ProblemDetails mapping into one shared place, keep the upload size limits and the `Idempotency-Key` / `Idempotent-Replayed` handling exactly as they are, check Swagger and the `.http` examples. Code moves only; existing test assertions must pass unchanged. Show a plan first; do not commit.

**What the AI did:**
- Plan shown before editing: an abstract `ClaimsControllerBase : ControllerBase` holding the existing `ToErrorResult` and `ErrorProblem` (and the `"code"` extension name), and three controllers deriving from it, each with `[ApiController]` and `[Route("api/v1/claims")]`.
- Follow-up at the author's request: `[ApiController]` moved from the three controllers onto `ClaimsControllerBase`, where it is inherited; each controller keeps its own `[Route("api/v1/claims")]`. Rebuilt and re-tested: 0 errors, Application 288/288, Infrastructure 237/237, API 52/52. The API tests include the automatic `400` responses that `[ApiController]` produces for bad input, so they show the attribute still applies.
- The split was done with a script that cut the original file at its action boundaries, so every action (attributes, XML comments, body) moved unchanged. The script then checked that every non-blank line of the original actions appears in the new files (none missing).
- `ClaimsController` now takes four services instead of six. `ClaimPaymentsController` holds the two idempotency header constants; `ClaimDocumentsController` holds `UploadRequestLimitBytes` with its `[RequestSizeLimit]` and `[RequestFormLimits]` attributes.
- The only change to existing code: `ToErrorResult` became `protected` instead of `private`. One test comment in `ApplicationRegistrationTests` (not an assertion) still said "every request builds ClaimsController, which depends on all the claim services", so it was reworded.
- README: solution layout, the API project's responsibilities, a note under the endpoint table naming the controllers, and the API conventions line about error mapping.

**What the author changed or rejected:** [TO BE COMPLETED BY THE AUTHOR after review]

**Notes for review:**
- The brief said 13 endpoints; the controller had 14 (8 + 3 + 3).
- Swagger now groups the endpoints under three tags (`Claims`, `ClaimPayments`, `ClaimDocuments`) instead of one, because Swashbuckle tags by controller name. Routes and contracts are unchanged. A `[Tags("Claims")]` attribute would restore one group if wanted.
- `ProtectYou.API.http` needed no change: its 14 requests (`/health` and 13 claim endpoints) use the same routes. It has no `status-counts` example; that was already the case and was not added here.

**Verification:**

| Check | Result |
|---|---|
| Baseline before the change | Build 0 errors; Application 288/288, API 52/52, Infrastructure 236/237. The failure was `Details_ReturnClaimAndRelatedData_OnlyForTheRequestedClaim`, the known history-order issue. |
| Build after | 0 errors, 0 warnings |
| Tests after (no assertion changed) | Application 288/288, Infrastructure 237/237, API 52/52: **577/577** |
| Swagger | Ran the built API in Development on port 5397 and read `/swagger/v1/swagger.json`: all 14 operations listed with the same paths and methods. The process was stopped afterwards. |

**Outcome:** Accepted; committed in `df3935d`.

---

### 2026-12-14 — Refactor, Step 2: helpers and service interfaces moved out of Application/Services

*In one line: Application/Services now holds only the six service implementations; helpers and interfaces moved to named folders, no logic changed.*

**Prompt (summary):** move `ActingAdjuster`, `ClaimErrors`, `ClaimHistoryEntries`, `ClaimMappings`, `ClaimStatusInvariant` and `UnitOfWorkTransactions` out of `Application/Services` into suitable folders, and the `IClaim*Service` interfaces into `Application/Interfaces/Services`; update namespaces, usings and DI; no logic changes; existing tests must pass unchanged. Then record the refactors considered and not done. Show a plan first; do not commit.

**What the AI did:**
- Plan shown before editing, then each file moved with `git mv` so its history follows it:
  - the six `IClaim*Service` interfaces → `Interfaces/Services/` (`ProtectYou.Application.Interfaces.Services`), matching the existing `Interfaces/Repositories/`;
  - `ClaimErrors` → `Errors/`; `ClaimMappings` → `Mappings/`;
  - `ActingAdjuster`, `ClaimHistoryEntries`, `UnitOfWorkTransactions` → `Common/` (`ProtectYou.Application.Common`);
  - `ClaimStatusInvariant` → `Rules/`, because it only checks the lifecycle matrix and `ClaimStatusRequirements`, which live there.
- In each moved file only the `namespace` line changed. Elsewhere only `using` lines changed: new namespaces added, and `using ProtectYou.Application.Services;` removed from files that no longer use any service implementation (the three controllers and two test files). The DI registration lines are unchanged; `ServiceCollectionExtensions` gained one `using`.
- One miss, caught by the build: a script added the new usings by looking for class names, so it missed `ClaimDetailsService`, which calls the `ExecuteInTransactionAsync` extension method without naming `UnitOfWorkTransactions`. The using was added. The test run that followed that failed build used the previous build's output, so it was not counted.
- README: the Application part of the solution layout (which also gained the missing `IDocumentStorage` and `ClaimDocumentService`), the Application row of project responsibilities, and a new "Refactors considered and not done" section under Known Limitations (below).

**Refactors considered and not done:**
- **Audit columns (`CreatedBy` / `UpdatedBy`):** not added. Every claim change made through the API is already recorded in `ClaimHistory` with the acting user and a UTC timestamp; the columns would need a schema change and a backfill late in the assessment.
- **Running the claim-detail reads in parallel:** rejected. The reads share one connection inside a SNAPSHOT transaction for a consistent view; one `SqlConnection` cannot run commands concurrently, and separate connections would lose that consistency. The better future option is one round trip with Dapper `QueryMultiple`.
- **The history insert loop in `ClaimFinancialService`:** at most two inserts inside one transaction, so not a performance issue; a multi-row insert is a possible tidy-up.
- **Reordering repository methods into CRUD order:** cosmetic; skipped to keep the diff focused.

These were checked against the code and schema before writing: no script defines `CreatedBy` or `UpdatedBy`; `ClaimHistory.ActionTakenOn` defaults to `SYSUTCDATETIME()`; the details read runs in `ExecuteInTransactionAsync(…, IsolationLevel.Snapshot)`; the assessment builds at most two history entries.

**What the author changed or rejected:** [TO BE COMPLETED BY THE AUTHOR after review]

**Verification:**

| Check | Result |
|---|---|
| Build | 0 errors. A full rebuild shows 3 warnings, all CS8765 in `tests/ProtectYou.Infrastructure.Tests/Fakes/FakeDatabase.cs`, a file this step did not touch; the same 3 appeared in the Step 1 baseline build. |
| Tests (no assertion changed) | Application 288/288, Infrastructure 237/237, API 52/52: **577/577** |

**Outcome:** Accepted; committed in `df3935d` (together with the controller split).

---

### 2026-12-14 — Database schema reference (`docs/database-schema.md`)

*In one line: A schema reference built from the catalog of a database created from scripts 001–010, checked against the setup script; no differences.*

**Prompt (summary):** create `docs/database-schema.md` for readers who want the table structure without reading the scripts: built from `database/001`–`010` applied in order, not from memory, cross-checked against `database/setup/ProtectYou_Setup.sql` with any difference reported; a Mermaid `erDiagram` first; one section per table with Column / Type / Required / Key / Rules, its indexes and one line on its purpose; the SMALLINT enum values with names; a "documentation only" note at the top; links from the README's database section and summary. Documentation only, no `.sql` or code change, no commit.

**What the AI did:**
- Read all ten numbered scripts. Then, rather than compare the scripts by eye, built two throwaway LocalDB databases: `ProtectYou_SchemaDocA` from `001`–`010` in order, and `ProtectYou_SchemaDocB` from a copy of the setup script with only its database name changed (the original file was not edited). Queried the same catalog views on both: every column (type, length, precision, nullability, collation, default), CHECK and default constraints, foreign keys, index key and included columns, and the snapshot-isolation setting. Both outputs were 112 lines and identical. Both databases were dropped afterwards, and a final query confirmed they were gone. The `ProtectYou` database was not touched.
- Wrote the document from database A's catalog. `NVARCHAR` lengths are shown in characters (the catalog reports bytes). Enum names were taken from `src/ProtectYou.Core/Enums/` and match the comments in the scripts.
- Checked two statements that are not in the catalog against the code: the document API response has no storage path (`ClaimDocumentItem`), and no Infrastructure SQL deletes rows, so idempotency keys are kept indefinitely.
- README: a link in the summary's Dapper design-decision bullet, a pointer at the top of "Database Design", and the file added to the solution layout.

**What the author changed or rejected:** [TO BE COMPLETED BY THE AUTHOR after review]

**Verification:**

| Check | Result |
|---|---|
| Scripts 001–010 vs setup script | Identical catalogs (112 lines each), so no differences to report |
| Mermaid diagram | Not rendered here; written in standard `erDiagram` syntax, so check that it renders on GitHub |
| Builds and tests | Not run: no code or `.sql` file changed |

**Outcome:** Accepted; committed in `7d88355`.

---

### 2026-12-14 — Final documentation fixes: ADR open points and journal outcomes

*In one line: The seven [TO CONFIRM] points in the ADRs replaced with my wording, and the last three journal outcomes closed.*

**Prompt (summary):** documentation only. Replace every [TO CONFIRM] marker in `docs/adr` with text I supplied, word for word, adjusting only the surrounding grammar; update the ADR index's sentence about the markers; close the three open outcomes with commits `df3935d` and `7d88355`; note in the ADR entry that I completed the open points; update the pace sentences in the reflection and the current-position line; no code or `.sql` changes; do not commit.

**What the AI did:**
- ADRs 0001 (two places), 0003, 0004, 0006 and 0007 (two places): inserted my text. In 0003 and 0006 the old bullet also said no comparison or discussion was recorded, which my text contradicts, so the whole bullet was replaced. In 0003, 0006 and 0001 the text follows the existing bold label, so its first word starts in lower case. `docs/adr/README.md` now says the remaining alternatives were completed by me on 2026-12-14.
- Journal: the outcomes of the controller split and helper moves now cite `df3935d`, and the schema reference cites `7d88355` (both commits checked with `git show`). Added one line to the ADR entry. Section 2's current position is dated 2026-12-14 and mentions the refactors and the schema reference. The reflection's pace paragraph now runs to 2026-12-14 and says "27 of my commits".

**Verification:** a search of `docs/adr` for the marker text and a search of this journal for open "pending … review" outcomes both return nothing. No build or tests: no code changed.

**Outcome:** pending my commit. Suggested commit message: "Resolve ADR open points and close journal outcomes".

---

### 2026-12-14 — README: quick start, troubleshooting, demo walkthrough and roadmap

*In one line: The README's run instructions, setup notes and limitations checked against the real config files, plus a demo walkthrough, troubleshooting table and phased roadmap.*

**Prompt (summary):** documentation only. Fix the summary's run instructions (prerequisites, development certificate, two terminals, a LocalDB line, the URLs to open); state the document-storage folder on every OS; say that `PROTECTYOU_TEST_SQLSERVER` is required on macOS and Linux; link the API section from "Run the API"; add a 5-minute demo walkthrough using only the prepared demo claims, a troubleshooting table built from existing text, two new limitations, grouped Known Limitations, and a phased "Future Scope (Roadmap)" behind a top-5 "What I would tackle next". Check every command, path, port and setting against the files; invent nothing; do not commit.

**What the AI did:**
- Checked against the files: `appsettings*.json` (connection strings, empty `DocumentStorage:RootPath`, `DevelopmentUser:UserId`), `launchSettings.json` (ports 7097 and 5239, `swagger` launch URL), `proxy.conf.json` (`/api` → `https://localhost:7097`, `"secure": false`), `angular.json` (`proxyConfig`), `docker-compose.yml` and `.env.example` (port 14333, `SQLSERVER_PORT`), the storage default in Infrastructure's `ServiceCollectionExtensions` (`Environment.SpecialFolder.LocalApplicationData` + `ProtectYou/Documents`), the test fixture's LocalDB default, `/health` in `HealthCheckExtensions`, the Node versions Angular 19 supports (`^18.19.1 || ^20.11.1 || >=22.0.0`), and the installed SDK and runtimes (SDK 9.0.318, runtimes 8.0.31 and 9.x).
- Two corrections to the brief, both reported to the author:
  - On macOS, .NET 8 maps `LocalApplicationData` to `~/Library/Application Support`, not `~/.local/share` (Microsoft's ".NET 8 breaking change: GetFolderPath behavior on Unix"). The README gives the macOS path that way. Not run on a Mac.
  - A 9.x SDK builds `net8.0`, but running needs the .NET 8 runtime (the projects set no roll-forward). The prerequisites line says so.
- Demo walkthrough: claims and actions only from the existing demo-data table. Values were read from the setup script (`CLM-2026-0005`: claimed 3,100, liability 2,900; `CLM-2026-0007`: approved 5,400), and the button labels and messages from the Angular templates (Update status, Edit assessment, Partially approve, Record payment, "Upload a document", "Payments cannot be recorded against a rejected claim."). Checked that no status rule applies to uploads, so step 6 says documents can still be uploaded on a rejected claim.
- Troubleshooting: seven rows, each taken from existing README text (connection, stale build, locked DLLs, certificate and the Linux `http` profile, port 14333, `ActingUserId`, script 010). Checked that every write service, uploads included, uses the acting-adjuster check.
- Known Limitations: the 38 existing bullets placed under eight headings by a script that failed if any bullet was left unplaced; none were exact duplicates, so none were merged. Two bullets added (no claim intake; rejection reason optional, confirmed in `UpdateClaimStatusRequestValidator` and by the absence of `POST /api/v1/claims`).
- Summary: "Known gaps" reranked to match the roadmap (claim intake first, information requests added, sorting moved into smaller gaps); "What I would tackle next" cut to the five requested items with a link to the new "Future Scope (Roadmap)" section before Assumptions.
- A script checked that every in-page link in the README resolves to a heading.

**What the author changed or rejected:** [TO BE COMPLETED BY THE AUTHOR after review]

**Verification:** documentation only; no build or tests. Not run: the Docker path, the macOS and Linux paths, and the walkthrough itself as one sequence (its steps match behaviour verified in earlier entries).

**Outcome:** pending my commit. Suggested commit message: "README: working quick start, troubleshooting, demo walkthrough and roadmap".

---

## Appendix B: Implementation Validation and Testing

### 2026-12-12 — Solution setup

| Check | Command | Result |
|---|---|---|
| Restore | `dotnet restore` | Succeeded for all projects |
| Build | `dotnet build ProtectYou.sln` | Succeeded, 0 warnings, 0 errors |
| Vulnerable packages | `dotnet list package --vulnerable --include-transitive` | No vulnerable packages reported for any project |
| Build after solution move | `dotnet build ProtectYou.sln` (from repository root) | Succeeded, 0 warnings, 0 errors |

### 2026-12-12 — SQL Server, Dapper, Repository and Unit of Work

| Check | Command / method | Result |
|---|---|---|
| Build (before tests were added) | `dotnet build ProtectYou.sln` | Succeeded, 0 warnings, 0 errors |
| Build (with tests) | `dotnet build ProtectYou.sln` | Succeeded, 0 warnings, 0 errors |
| Unit tests | `dotnet test ProtectYou.sln` | **18 passed**, 0 failed, 0 skipped |
| DI validation at startup | Ran the API DLL in Development (`ValidateOnBuild` and `ValidateScopes` are on in Development) and fetched `/swagger/v1/swagger.json` | Started; Swagger returned 200 |
| `/health` | `GET /health`, served by the Development instance (LocalDB) | 200: `{"status":"Healthy","checks":[{"name":"database","status":"Healthy","description":"Database connection succeeded."}]}`. Not intended; see "Mistakes made by the AI" |
| `/health` failure path | Planned against the default `localhost` configuration | **Not run** (skipped by the user) |
| Vulnerable packages | `dotnet list package --vulnerable --include-transitive` | API, Application, Core, Infrastructure: none. **Infrastructure.Tests: two High advisories** in transitive `System.Net.Http` 4.3.0 and `System.Text.RegularExpressions` 4.3.0, pulled in by the xUnit 2.5.3 template packages. An upgrade to xUnit 2.9.3 and current 3.x runner / 17.x Test SDK was proposed but **not run** (skipped by the user). Test-only; not shipped with the API. |

Environment note: `dotnet run` failed with "Access is denied" when starting the generated `ProtectYou.API.exe`, so the API was run as `dotnet bin\Debug\net8.0\ProtectYou.API.dll`. This looks like a local policy restriction on the app host executable; it was not investigated further.

### 2026-12-12 — `ProtectYouDbContext` refactor

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln` | **Failed for an environmental reason, not compilation:** MSB3027 could not copy `ProtectYou.Infrastructure.dll` into `src/ProtectYou.API/bin`, because the API instance started in the previous task (`dotnet bin\Debug\net8.0\ProtectYou.API.dll --urls http://localhost:5299`, PID 44432) still had the file open. All other projects built. |
| API compilation | `dotnet build src/ProtectYou.API/ProtectYou.API.csproj -o <temp folder>` | Succeeded, 0 warnings, 0 errors |
| Unit tests | `dotnet test ProtectYou.sln --no-build` | **34 passed**, 0 failed, 0 skipped |
| Leftover references | `rg "DbSession\|_session" src tests` | None |

The locked-file failure will clear once that API process is stopped. The AI did not stop it, because the user had skipped that step earlier.

### 2026-12-12 — Repositories and models removed

| Check | Command / method | Result |
|---|---|---|
| Leftover references | `rg` for the removed type names and `ProtectYou.Core.` usings in `src` and `tests` | None |
| Solution build | `dotnet build ProtectYou.sln` | Same environmental failure (MSB3027/MSB3021): the API's `bin` DLLs are locked by the still-running API process (PID 44432). All 30 warnings are file-copy retries from that lock. |
| API compilation | `dotnet build src/ProtectYou.API/ProtectYou.API.csproj -o <temp folder>` | Succeeded, 0 warnings, 0 errors |
| Unit tests | `dotnet test ProtectYou.sln --no-build` | **30 passed**, 0 failed, 0 skipped |

### 2026-12-12 — Database tables, entities and Dapper repositories

The API process from an earlier task (PID 44432) still locks `src/ProtectYou.API/bin`. To avoid stopping it, the solution was built and tested with `--artifacts-path` pointing at a temporary folder, which builds every project without writing to the locked folder.

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln --artifacts-path <temp>` | Succeeded, 0 warnings, 0 errors |
| All tests | `dotnet test ProtectYou.sln --artifacts-path <temp> --no-build` | First run: 63 passed, 1 failed (the flaky ordering test above). After the fix: **64 passed**, 0 failed, 0 skipped, on three consecutive runs |
| Test database cleanup | Count of `ProtectYou_IntegrationTests_%` databases on LocalDB after the runs | 0 |
| Scripts against the `ProtectYou` database | `sqlcmd -d ProtectYou -i database\00N_*.sql` (twice) plus catalog queries | **Not run** (skipped by the user). The `ProtectYou` database still has no tables |
| Scripts in a fresh database | Integration fixture: `CREATE DATABASE`, then all six scripts run **twice** | Succeeded both times (proves creation order and re-runnability) |

`DocumentRepository.DeleteAsync` was removed after these runs, together with the delete assertions in `DocumentRepository_CreatesAndReads`, which now asserts missing-document lookups instead. **The rebuild and test rerun after that removal were not run** (skipped by the user). The results above therefore describe the code with `DeleteAsync` still present. The removal was verified by the next run below.

### 2026-12-12 — Query classes and context Dapper wrappers

| Check | Command / method | Result |
|---|---|---|
| Leftover connection handling | `rg "using Dapper\|GetOpenConnectionAsync\|CreateCommand" src/ProtectYou.Infrastructure/Repositories` | None |
| Solution build | `dotnet build ProtectYou.sln --artifacts-path <temp>` | Succeeded, 0 warnings, 0 errors |
| All tests | `dotnet test ProtectYou.sln --artifacts-path <temp> --no-build` | **64 passed**, 0 failed, 0 skipped (also covers the `DeleteAsync` removal) |
| Test database cleanup | Count of `ProtectYou_IntegrationTests_%` databases | 0 |

### 2026-12-12 — Database models and AutoMapper

| Check | Command / method | Result |
|---|---|---|
| Solution build and tests | `dotnet build` / `dotnet test` with `--artifacts-path` | **Not run.** The commands were skipped in this session, so no pass count is claimed. |

These were first run in the next task. The production code compiled. The tests had the three problems described in that task's entry; they were fixed there.

### 2026-12-12 — Milestone 1: Claims Listing API

The API instance from an earlier task (PID 44432, `dotnet bin\Debug\net8.0\ProtectYou.API.dll --urls http://localhost:5299`, started 21:44) was still running and was left running.

| Check | Command / method | Result |
|---|---|---|
| Restore | `dotnet restore ProtectYou.sln` | Succeeded. The two new test projects were restored; the other 5 were up to date |
| Solution build (as requested) | `dotnet build ProtectYou.sln` | **Failed for an environmental reason, not compilation:** 6 errors MSB3027/MSB3021, because PID 44432 locks `ProtectYou.Core.dll`, `ProtectYou.Application.dll` and `ProtectYou.Infrastructure.dll` in `src/ProtectYou.API/bin`. There were no compiler errors |
| Solution build | `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` | Succeeded: 0 errors, 3 warnings (the existing CS8765 nullability warnings in `tests/…/Fakes/FakeDatabase.cs`) |
| First test run | `dotnet test ProtectYou.sln --artifacts-path … --no-build` | Application 41/41 passed. Infrastructure 99 passed, 1 failed (the `IMapper` lifetime assertion). API 5 passed, 11 failed (the `[Produces]` content type). An earlier Infrastructure-only run had also shown the compile error and 9 `ILoggerFactory` failures, fixed before this run |
| Final test run | Same command after the fixes | **157 passed, 0 failed, 0 skipped**: Application.Tests 41, Infrastructure.Tests 100, API.Tests 16 |
| SQL Server integration tests only | `dotnet test tests\ProtectYou.Infrastructure.Tests --filter "Category=Integration"` | **48 passed** against a throwaway LocalDB database, including all 16 `ClaimSearchTests` |
| Test database cleanup | `SELECT COUNT(*) FROM sys.databases WHERE name LIKE 'ProtectYou[_]IntegrationTests[_]%'` on LocalDB | 0 |
| Manual call of `GET /api/v1/claims` against the `ProtectYou` database | Not attempted | **Not run.** The `ProtectYou` database has no schema, and the user has previously chosen not to touch it |

### 2026-12-13 — Milestone 2: Claim details and status transitions

An API instance started from Visual Studio (PID 1736, also locked by Visual Studio PID 8480) was running and locked `src/ProtectYou.API/bin`. The AI did not start or stop it.

| Check | Command / method | Result |
|---|---|---|
| Baseline before changes (run during the review earlier the same day, same commit `05c282e`) | `dotnet build ProtectYou.sln --artifacts-path <temp>`; `dotnet test … --filter "Category!=Integration"` | Build 0 errors, 3 existing CS8765 warnings; 109 passed (41 Application, 52 Infrastructure unit, 16 API) |
| Application tests | `dotnet test tests/ProtectYou.Application.Tests --artifacts-path <temp>` | **251 passed**, 0 failed on the first run |
| Infrastructure tests (unit + SQL Server) | `dotnet test tests/ProtectYou.Infrastructure.Tests --artifacts-path <temp>` | **107 passed**, 0 failed on the first run |
| API tests | `dotnet test tests/ProtectYou.API.Tests --artifacts-path <temp>` | **37 passed**, 0 failed on the first run |
| Solution build (as requested) | `dotnet build ProtectYou.sln` | **Failed for an environmental reason, not compilation:** 6 errors MSB3027/MSB3021, because PID 1736 locks `ProtectYou.Core.dll`, `ProtectYou.Application.dll` and `ProtectYou.Infrastructure.dll` in `src/ProtectYou.API/bin`. No compiler errors |
| Solution build | `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` | Succeeded: 0 errors, 3 warnings (the existing CS8765 warnings in `FakeDatabase.cs`) |
| Full test run | `dotnet test ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts --no-build` | **395 passed, 0 failed, 0 skipped**: Application.Tests 251, Infrastructure.Tests 107, API.Tests 37 |
| SQL Server integration tests only | `dotnet test tests\ProtectYou.Infrastructure.Tests --filter "Category=Integration"` | **55 passed** against a throwaway LocalDB database, including the 7 new `ClaimWorkflowIntegrationTests` |
| Test database cleanup | `SELECT COUNT(*) FROM sys.databases WHERE name LIKE 'ProtectYou[_]IntegrationTests[_]%'` | 0 |
| Manual calls against the `ProtectYou` database | Not attempted | **Not run.** Script 007 has not been applied to `ProtectYou` |

No test failed in this task, so no fixes were needed after the runs.

### 2026-12-13 — `IUserContext` and LocalDB-backed API tests

The Visual Studio API instance still locked `src/ProtectYou.API/bin`, so builds used a separate artifacts folder.

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` | Succeeded: 0 errors, 3 existing CS8765 warnings in `FakeDatabase.cs` |
| Full test run | `dotnet test ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts --no-build` | **279 passed, 0 failed, 0 skipped**: Application.Tests 156, Infrastructure.Tests 107, API.Tests 16 (against a throwaway LocalDB database) |
| Test database cleanup | `SELECT COUNT(*) FROM sys.databases WHERE name LIKE 'ProtectYou[_]IntegrationTests[_]%'` | 0 |
| Manual calls against the `ProtectYou` database | Not run by the AI | Left to the user, by their choice |

No test failed.

### 2026-12-13 — One-file setup script

All checks used throwaway LocalDB databases (`ProtectYou_SetupCheck_12475` and `…_Ref`), with the database name substituted in a scratch copy of the script; both were dropped afterwards (count of `ProtectYou[_]SetupCheck%` databases: 0). The `ProtectYou` database was not touched.

| Check | Method | Result |
|---|---|---|
| Runs cleanly, twice | `sqlcmd -E -C -b -i` on the copy, two runs | Both exit 0; identical row counts: User 11, Policy 8, Claim 12, ClaimHistory 20, ClaimPayment 7, Document 9 |
| Schema identical to the numbered scripts | A second database built from `database/001`–`007`; columns (type, length, precision, nullability, order), check/default/FK/PK/unique constraints with definitions, and index columns compared with `diff` | 106 lines each, identical |
| Data obeys the API rules | SQL query per claim: amount requirement for its status, completed payments ≤ approved, incident date within the policy and before creation, latest status history equals the status, `UpdatedOn` equals the last history time, adjuster is of type Adjuster | All 12 claims pass |
| Endpoints against the demo data | Built API (`--artifacts-path` output) started on port 5299 against the copy, `DevelopmentUser__UserId` = first demo adjuster; health, list, details and 12 status calls | `/health` 200; list returns demo claims; details of `CLM-2026-0009` show settled 10000, remaining 20000, USD. Transitions: 0001→UnderReview 200, 0003→Approved 200, 0004→PartiallyApproved 200, 0005→Approved 409 `StatusRequirementsNotMet`, 0006→UnderReview 200, 0007→Settled 409 `StatusRequirementsNotMet`, 0008→Settled 200, 0009→PartiallySettled 200, 0010→Settled 409 `StatusRequirementsNotMet`, 0011 and 0012→UnderReview 409 `InvalidStatusTransition`; a claimant ID in `X-Adjuster-Id` gave 400 `ActingUserId` |

The API process started for this check was stopped afterwards. Solution build and tests were not re-run: no C# code changed (only `appsettings.Development.json`, the `.http` file and documentation).

### 2026-12-13 — Milestone 3: Financial assessment, approval, payments and history

The Visual Studio API instance may hold `src/ProtectYou.API/bin`, so all builds used a separate artifacts folder.

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` | Succeeded: 0 errors. One new warning (CS8602 in the new integration test) was fixed; the final build has only the 3 existing CS8765 warnings in `FakeDatabase.cs` |
| Full test run | `dotnet test ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts --no-build` | **385 passed, 0 failed, 0 skipped** on the first run: Application.Tests 211, Infrastructure.Tests 152 (100 integration), API.Tests 22 |
| Integration tests repeated (timing-sensitive lock and concurrency tests) | `dotnet test … --no-build --filter "Category=Integration"`, twice | Both runs: API.Tests 22 passed, Infrastructure.Tests 100 passed, 0 failed |
| Test database cleanup | `SELECT COUNT(*) FROM sys.databases WHERE name LIKE 'ProtectYou[_]IntegrationTests[_]%'` | 0 |
| Manual calls against the `ProtectYou` database | Not run by the AI | Left to the user |

No test failed, so no fixes were needed after the runs.

### 2026-12-13 — Status endpoint restricted to manual workflow transitions

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` | Succeeded: 0 errors, the 3 existing CS8765 warnings in `FakeDatabase.cs`. An earlier build failed (CS0117) because the old integration test still referenced the removed `StatusRequirementsNotMet`; fixed by replacing that test |
| Full test run | `dotnet test ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts --no-build` | **412 passed, 0 failed, 0 skipped**: Application.Tests 221, Infrastructure.Tests 164, API.Tests 27 |
| Test database cleanup | `SELECT COUNT(*) FROM sys.databases WHERE name LIKE 'ProtectYou_IntegrationTests_%'` | 0 |
| Manual calls against the `ProtectYou` database | Not run by the AI | Left to the user |

### 2026-12-13 — Payment idempotency, error handling and payment status lifecycle

| Check | Command / method | Result |
|---|---|---|
| Build after idempotency and error handling | `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` | 0 errors; one new CS8602 in a new test fixed; then only the 3 existing CS8765 warnings |
| Full test run after idempotency and error handling | `dotnet test … --no-build` | **444 passed, 0 failed**: Application 230, Infrastructure 181, API 33 |
| Integration tests repeated | `dotnet test … --no-build --filter "Category=Integration"`, twice | Run 1: API 33 passed; Infrastructure 128 passed, **1 failed** (`Details_ReturnClaimAndRelatedData_OnlyForTheRequestedClaim`, history order with equal timestamps; see the journal entry). Run 2: all passed. A further loop to capture the failure output was stopped by the user |
| Build after the payment status lifecycle | same build command | 0 errors, the 3 existing CS8765 warnings |
| Full test run after the payment status lifecycle | `dotnet test … --no-build` | **475 passed, 0 failed, 0 skipped**: Application 246, Infrastructure 195, API 34 |
| Setup script (now with 008, 009 and the 1–7 CHECK) | Copy with the database renamed to a throwaway `ProtectYou_SetupCheck_*`, run twice on LocalDB with `sqlcmd -b`, then dropped | Both runs exit code 0; 7 tables; `CK_ClaimHistory_FieldName` = `FieldName >= 1 AND <= 7`; 12 demo claims. (A first attempt from Git Bash failed before connecting, with a sqlcmd argument error; rerun from PowerShell.) |
| Manual calls against the `ProtectYou` database | Not run by the AI | Left to the user |

### 2026-12-13 — Error-handling review and consistent claim details

| Check | Command / method | Result |
|---|---|---|
| Solution build | `dotnet build ProtectYou.sln --artifacts-path $env:TEMP\protectyou-artifacts` | 0 errors, the 3 existing CS8765 warnings |
| Full test run | `dotnet test … --no-build` | **480 passed, 0 failed, 0 skipped**: Application 246, Infrastructure 197, API 37 |
| The snapshot test detects inconsistency | Read temporarily switched to READ COMMITTED, only that test run, then restored | Failed as expected (`Assert.Empty() Failure`); passed again after the restore |
| Setup script with 010 | Renamed throwaway copy, run twice on LocalDB, then dropped | Both runs exit 0; `snapshot_isolation_state_desc` = `ON`; 7 tables; 12 claims |
| Manual calls against the `ProtectYou` database | Not run by the AI | Left to the user |

### Automated tests

`tests/ProtectYou.Infrastructure.Tests`. Test counts so far:

- 18 on the first run (2026-12-12).
- 34 after the `ProtectYouDbContext` refactor.
- 30 after the first repositories were removed.
- **64** after the database layer task: 34 unit tests and 30 SQL Server integration tests.
- 75 after the AutoMapper task (first run in the following task).
- **100** after the Claims Listing API: 52 unit tests and 48 SQL Server integration tests. The solution total is **157**, including `ProtectYou.Application.Tests` (41) and `ProtectYou.API.Tests` (16).
- **107** after Milestone 2: 52 unit tests and 55 SQL Server integration tests. The solution total is **395**: `ProtectYou.Application.Tests` 251 (theories over every status pair account for most of the increase) and `ProtectYou.API.Tests` 37.
- **107** after the `IUserContext` change (unchanged). The solution total is **279**: `ProtectYou.Application.Tests` 156 (service tests removed; rule tests kept) and `ProtectYou.API.Tests` 16 (list endpoint only, now against LocalDB).
- **152** after Milestone 3: 52 unit tests and 100 SQL Server integration tests (45 new in `ClaimFinancialIntegrationTests`). The solution total is **385**: `ProtectYou.Application.Tests` 211 and `ProtectYou.API.Tests` 22.
- **164** after restricting the status endpoint: 52 unit tests and 112 SQL Server integration tests. The solution total is **412**: `ProtectYou.Application.Tests` 221 and `ProtectYou.API.Tests` 27.
- **181** after payment idempotency and error handling; solution total **444** (Application 230, API 33).
- **195** after the payment status lifecycle; solution total **475** (Application 246, API 34).
- **197** after the error-handling review and consistent claim details; solution total **480** (Application 246, API 37).
- **201** after the status-counts endpoint; solution total **498** (Application 255, API 42).
- **206** after the approved-amount limit; solution total **503** (Application 255, API 42).
- **233** after document management; solution total **563** (Application 283, API 47).
- **237** after the exposure summary; solution total **577** (Application 288, API 52). Infrastructure later showed intermittent failures in two ordering tests (history and payment history); see Phase 4.

Frontend (`src/ProtectYou.Web`, Karma and Jasmine): 26 tests after the scaffold, then 50, 57, 58, 77, 103, 125, 127, 128 and 148 as features were added, and **154** after the exposure summary.

Milestone 3 coverage (the requested scenarios):
- Negative and zero amounts: validator unit tests. A zero liability is accepted; a zero approval or payment is rejected.
- Approval above the estimated liability, above the claimed amount, without an assessment, full and partial: integration tests (and an API test for the first).
- Pending and failed payments, partial and full settlement, the cumulative limit, rejected, settled and unapproved claims, stale row versions, and rollback after a failed history insert: integration tests.
- Concurrent payments: a lock-blocking test and a 5-request race (integration).
- Settled and remaining calculations: rule tests, integration and API.
- Duplicate payment references: not applicable, because the schema has no uniqueness.

Milestone 2 coverage (the 12 requested scenarios). **Revised after the `IUserContext` change:** the service and API tests named below were deleted at the user's request. What remains: scenarios 5–7 and 9 by the rule and validator tests (`ClaimStatusTransitionsTests`, `UpdateClaimStatusRequestValidatorTests`); 1–4, 10, 11 and 12 by `ClaimWorkflowIntegrationTests` against SQL Server, plus `ClaimSettlementTests` for 4; 8 (missing claim) and every HTTP status code and response shape for the two endpoints are checked manually only. The original table, as first implemented:

| # | Scenario | Where |
|---|---|---|
| 1 | Details found | `ClaimDetailsServiceTests`, `ClaimWorkflowIntegrationTests`, API `GetDetails_ExistingClaim_Returns200WithTheDetailShape` |
| 2 | Details not found | Service, integration and API (`404` `ClaimNotFound`); malformed and empty IDs give `400` |
| 3 | Related data, only for the requested claim | Service (in memory) and integration (SQL Server, with a second claim's payments, documents and history present) |
| 4 | Settled and remaining amounts | `ClaimSettlementTests`, service and integration (completed only; remaining null without approval) |
| 5 | Every allowed transition (11) | `ClaimStatusTransitionsTests` and `ClaimStatusServiceTests` theories, with amounts that meet each status's requirements |
| 6 | Every invalid transition (53 pairs, including same-status) | Same two classes; amounts deliberately satisfy the requirements, so only the matrix rejects |
| 7 | Terminal statuses | Rules and service (`detail` says the status is terminal); API `409` |
| 8 | Missing claim | Service (`404`, rolled back) and API |
| 9 | Invalid status value | Validator (0, 9, −1), service (0, 9, 99) and API (`99`, `0`, a name, missing) |
| 10 | RowVersion conflict | Service (stale token; update returning false); integration with real ROWVERSION (stale token after another change; a row changed between read and write); API `409 ConcurrencyConflict` |
| 11 | History entry on success | Service (actor, field, old and new names, trimmed reason) and integration (row read back from SQL Server) |
| 12 | Rollback when the history insert fails | Service (rollback called, commit not, exception rethrown, rollback not cancellable) and integration (a real foreign-key violation leaves status, row version and `UpdatedOn` unchanged, with no history row) |

Claims Listing API coverage:

- **Application (no database):**
  - Every validator rule and its boundaries (page size 1 and 100 valid, 0 and 101 invalid; page number `int.MaxValue` valid; undefined statuses 0, 9 and -1; from after to; 51-character claim number; empty GUID), with multiple errors reported together.
  - The service maps every filter into `ClaimListCriteria`, trims the claim number (blank means no search), and does not call the repository for an invalid query.
  - `int.MaxValue` page number gives offset 214,748,364,600.
  - The same `CancellationToken` reaches the repository.
  - `PagedResult` page counts, including `int.MaxValue` totals without overflow.
  - `AddApplication` lifetimes and resolution.
- **Infrastructure unit:**
  - `DbClaimListItem → ClaimListItem` mapping, including the `short`-to-`ClaimStatus` conversion.
  - Search parameters: `Int16` status, `Guid`, `Date`, `Int64` offset equal to `(int.MaxValue - 1) * 100`, typed NULLs when unfiltered, and the escaped pattern.
  - `ToContainsPattern` for plain text, `%`, `_`, `[`, `\` and `\%`.
- **Infrastructure SQL Server (`ClaimSearchTests`):**
  - Filtering by adjuster (also checks every list column) and by status.
  - The incident-date range is inclusive at both ends; each bound also works alone.
  - Claim number matches anywhere in the number.
  - **Literal matching:** `A%B` does not match `AXB`, `C_D` does not match `CXD`, `E[F]G` does not match `EFG`, and `H\I` does not match `HI`. Without escaping, each of these would match the wrong row or both rows.
  - Filters are combined with AND.
  - Sort is `CreatedOn DESC`, then `ClaimNumber DESC` for equal timestamps.
  - 12 rows in pages of 10 give 10 and then 2 rows, with the totals on both pages.
  - A page past the end is empty but keeps the totals.
  - `int.MaxValue` page number with size 100 returns an empty page and correct totals from real SQL Server, with no overflow.
  - No matches gives an empty page with 0 total pages.
  - An already-cancelled token throws `OperationCanceledException`.
- **API (`WebApplicationFactory`, fake repository):**
  - `200` with the expected JSON shape (camelCase, `incidentDate` as `yyyy-MM-dd`, numeric status, null `approvedAmount`, totals).
  - Defaults are page 1 and size 10.
  - Every query parameter binds; the claim number is trimmed and `%` is kept as a literal.
  - Numeric `claimStatus` is accepted, and `pageNumber=2147483647` is accepted.
  - `400` `application/problem+json` with the offending field in `errors` for each validator rule and for unparseable values (`claimStatus=NotAStatus`, `pageNumber=abc`, a bad date, a bad GUID). The repository is never called for these.
  - The repository receives a cancelable request token.

The integration tests (trait `Category=Integration`) run against a throwaway LocalDB database:

- **Schema:**
  - The script order.
  - Exactly six tables.
  - Every PK and unique key.
  - All nine foreign keys with their columns.
  - All CHECK and DEFAULT constraint names.
  - All nonclustered indexes.
  - Column types and nullability against the conventions.
  - Each Claim amount rule, the Policy date and coverage rules, payment amount, file size, user type, a foreign key and claim-number uniqueness, each rejected by SQL Server.
- **Repositories:**
  - Every column round-trips for each entity, including `DateOnly`, `decimal`, nullable values and `RowVersion`.
  - Enums are stored as `SMALLINT` numbers.
  - Lookups by number, adjuster, status, email, type and user.
  - Missing records return `null` or an empty list.
  - Claim update persists only the mutable fields, refreshes `UpdatedOn` and `RowVersion`, and returns `false` for a stale `RowVersion` or a missing claim.
  - History ordering and nullable `ActionTakenBy`.
  - The completed-payment sum counts only Completed payments, including after a status update.
- **Unit of Work (resolved through the real DI registration):**
  - Commit persists a claim update and its history together.
  - Rollback discards claim, history, payment and document writes.
  - A SQL failure mid-transaction rolls back the earlier writes.
  - Repositories share one connection, and `@@TRANCOUNT` is 1 on it. A document insert succeeds against an uncommitted claim, which only works when both run in the same transaction.

Unit test coverage:

- **`ProtectYouDbContext`:**
  - No connection created at construction.
  - Opens on first use and reuses one connection.
  - Reopens after a connection loss when no transaction is active, but throws when a transaction is active.
  - Begin uses the scope's connection; nested begin throws and keeps the existing transaction.
  - Commit and rollback end the transaction; a failed commit rethrows and leaves no active transaction.
  - Commit or rollback without a transaction throws; a new transaction can start after a commit.
  - Async and sync disposal release the transaction and connection; disposal is idempotent; every operation throws `ObjectDisposedException` after disposal.
- **DI scope test:** a transaction begun through the resolved `IUnitOfWork` is visible on the scope's `ProtectYouDbContext`. Disposing the scope disposes the uncommitted transaction (without committing) and the connection.

Tests from the first run:

- **Unit of Work:**
  - Begin opens one connection and starts a transaction.
  - Commit and rollback complete, dispose and clear the transaction.
  - Begin-while-active, commit or rollback with no transaction, and commit-after-commit all throw.
- **Transaction demonstration:** update claim, then insert history. On success, both commands run on the same connection and the same transaction, and it commits. When the history insert fails, both ran in that transaction and it rolls back without committing.
- **Repositories outside a transaction:** reuse the scope's single connection, with no transaction.
- **`GetStatusAsync`:** returns `null` for a missing claim.
- **Disposal:** disposing the session disposes an uncommitted transaction and the connection.
- **DI registration** (`ValidateScopes` and `ValidateOnBuild`):
  - All services resolve.
  - The Unit of Work exposes the same repository instances the scope resolves.
  - One `DbSession` per scope, different across scopes.
  - A missing or blank connection string throws.
- **`SqlConnectionFactory`:** returns a new, closed `SqlConnection` on each call.

Status transitions and the approval and settlement amount requirements are covered from Milestone 2; the assessment, approval, cumulative payment limit and payment-driven settlement from Milestone 3.

### Manual testing

See the runtime checks in the tables above and in the frontend entries. The AI made only read-only `GET` calls against my `localhost` `ProtectYou` database (list, status counts and details, during the caseload and claim details work). Every write it exercised ran against a throwaway copy of the demo data. The list endpoint is covered by API tests against LocalDB; the details and status endpoints by the SQL Server integration tests and rule tests, with HTTP-level checks left to the user's manual testing against LocalDB.
