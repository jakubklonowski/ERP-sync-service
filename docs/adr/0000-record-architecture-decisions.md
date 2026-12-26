# ADR-000: Record architecture decisions

- Status: Accepted
- Date: 2026-12-26

## Context

The service makes choices (data access, messaging, idempotency, contract versioning) whose reasons are not visible in the code. Without a record they get reopened or changed by accident, both by people and by AI assistants working in the repository.

## Decision

We record each architecturally significant decision as an ADR in `docs/adr`, named `NNNN-short-title.md`, with a status and the sections Context, Decision and Consequences.

An accepted ADR is not rewritten. A changed decision gets a new ADR, and the old one is marked as superseded by it.

## Consequences

- The reasoning is versioned and reviewed together with the code.
- Each significant change costs a short document.
- Code that contradicts an ADR requires a superseding ADR first.
