# ERP Sync Service

.NET 10 worker + minimal API that consumes integration events (RabbitMQ) and writes them into a simulated legacy ERP database (SQL Server, Dapper), and generates XSD-validated XML reports.

## Before any task
- Read `CLAUDE.local.md` too, if it exists.
- Read the task's spec in `docs/specs/`, if there is one. New specs start from `docs/specs/_template.md`.
- Work only on the task named in the prompt.

## Workflow (spec-driven)
Stages in order; do not start the next one early.
1. **Requirements** — a spec with goal, scope and numbered acceptance criteria (AC). If they are unclear or missing, ask; do not invent behaviour.
2. **Plan** — files to change, tests to write, open questions. Wait for approval.
3. **Tests** — named after the AC IDs, failing for the expected reason. The owner reviews them before any implementation.
4. **Code** — the minimum that makes the approved tests pass.
5. **Review** — build, format check and tests are green, deviations from the spec are reported, the owner reviews the diff.

Tasks with no behaviour to specify (scaffolding, CI, docs) skip stages 1 and 3.

## Commands
- Build: `dotnet build -warnaserror`
- Format check: `dotnet format --verify-no-changes`
- Fast tests: `dotnet test --filter "Category!=Integration"`
- Integration tests (Docker required): `dotnet test --filter "Category=Integration"`
- Local infra: `docker compose up -d`
- Test runner is Microsoft.Testing.Platform (`global.json`): `--filter` works, VSTest-only switches such as `-nologo` do not.
- A Claude Code Stop hook (`.claude/hooks/verify.sh`) runs build, format check and fast tests when files other than Markdown changed.
- CI (`.github/workflows/ci.yml`) runs build, format check and all tests on pull requests and on `main`.

## Layout
- `src/ErpSync.Contracts` — v1 message records, no dependencies
- `src/ErpSync.Core` — mapping, report generation, ports (interfaces)
- `src/ErpSync.Infrastructure` — Dapper, RabbitMQ.Client, inbox, DbUp scripts
- `src/ErpSync.Worker` — host that consumes the messages
- `src/ErpSync.Api` — host that serves reports and sync status
- `tests/*` — Unit, Integration (Testcontainers), Contract, Architecture
- `docs/contracts` — JSON Schemas and sample messages of the v1 contracts
- `docs/adr` — architecture decision records
- `docker/rabbitmq` — RabbitMQ policy, imported by the `rabbitmq-setup` service in `docker-compose.yml`

## Hard rules
- Never run git commands that change state (commit, push, reset, checkout, stash). Read-only git is fine.
- Never modify an approved test to make it pass; stop and explain.
- Never edit an existing DbUp script or a published `*.v1` contract.
- No EF Core, MassTransit, MediatR, AutoMapper, FluentAssertions. No new NuGet package without asking.
- `ErpSync.Core` has no NuGet packages; an architecture test enforces it. If Core needs one (e.g. `Microsoft.Extensions.Logging.Abstractions`), ask first; once approved, turn that test into an allowlist instead of removing it.

## Versions
- Use the latest stable version of every dependency (NuGet, SDK feature band, GitHub Actions, Docker images), pinned explicitly. If the latest one breaks something or changed its licence, say so and let the owner decide.
- Target framework stays `net10.0` (LTS).

## Style
- Nullable reference types respected; no `!` to silence warnings without a reason.
- `async` all the way with `CancellationToken`; structured logging with message templates.
- Records for contracts and DTOs; explicit SQL in Infrastructure only.
- Tests: xUnit, AC IDs in test names (`AC_1_3_...`), integration tests tagged `[Trait("Category", "Integration")]`.
