# ERP Sync Service

## What & why

A .NET 10 service that consumes integration events from RabbitMQ and writes them into a simulated legacy ERP database (SQL Server, Dapper). It also generates XSD-validated XML reports.

Status: early setup. The solution, test projects and CI are in place; no business behaviour is implemented yet.

## Architecture

| Project | Responsibility |
|---------|----------------|
| `src/ErpSync.Contracts` | versioned message records, no dependencies |
| `src/ErpSync.Core` | mapping, report generation, ports |
| `src/ErpSync.Infrastructure` | Dapper, RabbitMQ.Client, inbox, DbUp scripts |
| `src/ErpSync.Worker` | host that consumes messages |
| `src/ErpSync.Api` | host that serves reports and sync status |
| `tests/*` | unit, integration, contract and architecture tests |

<!--TODO: diagram of the message flow.-->

## Quickstart

Requires the .NET SDK version from `global.json`.

```sh
dotnet build -warnaserror
dotnet test --filter "Category!=Integration"
```

Integration tests (`dotnet test --filter "Category=Integration"`) require Docker.

To run the build, format check and fast tests before every push, enable the git hook once per clone (`git push --no-verify` skips it):

```sh
git config core.hooksPath .githooks
```

<!-- TODO: running the service locally.-->

## Decisions

Architecture decision records live in [`docs/adr`](docs/adr).

- [ADR-000: Record architecture decisions](docs/adr/0000-record-architecture-decisions.md)

## How AI was used

<!-- TODO.-->

## Known limitations

<!-- TODO.-->
