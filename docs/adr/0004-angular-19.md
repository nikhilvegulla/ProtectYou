# ADR 0004: Angular 19

**Status:** Accepted · **Date:** 2026-12-12

## Context

The adjuster's work is route- and form-heavy: a filtered, paginated caseload with its state in the URL, then a claim page with several workflow dialogs (status change, assessment, approval, record payment, payment status) that each validate input, show field errors from the API, confirm before submitting and handle concurrency conflicts.

## Decision

Angular 19 with standalone components, strict TypeScript and strict templates, typed Reactive Forms, RxJS for request orchestration, signals for local UI state, and SCSS. No NgRx and no UI component library. The version is set by the engineering standards.

## Alternatives considered

- **React (or Svelte):** the README records the trade-off: Angular is "heavier than React or Svelte for a small app, but the structure pays off for a form-heavy internal tool". I also know Angular better, so I could build the forms and dialogs faster within the time available. React would suit a smaller app, or a team already standardised on it; nothing outside the frontend depends on the choice.
- **A state library (NgRx):** not used; the standards allow one only with a demonstrated requirement.

## Consequences

- Typed forms and validators fit the dialogs; lazy-loaded routes fit the two pages; dependency injection gives one `ApiService` base for all entity services; RxJS `switchMap` cancels outdated caseload requests.
- Strict typing end to end, with DTOs mirroring the backend contract. They are hand-written, and nothing checks them against the API automatically.
- More framework and boilerplate than a lighter library for a two-page app.

*Sources: README "Why Angular 19", "Frontend engineering standards"; journal §3; standards §7.*
