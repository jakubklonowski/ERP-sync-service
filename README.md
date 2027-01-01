# ERP Sync Service

[![CI](https://github.com/jakubklonowski/ERP-sync-service/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/jakubklonowski/ERP-sync-service/actions/workflows/ci.yml)

## Description

A .NET 10 service that passes data from an online shop to an old ERP. This is a portfolio project.

Status: early setup, no business behaviour is implemented yet.

```text
shop  →  RabbitMQ  →  ERP Sync Service  →  legacy ERP (simulated by SQL Server)
```

### The simulated ERP

Many companies run an old ERP that is too important to replace, while newer systems still have to pass data to it.
In this project I try to show how I would do that - **this project is about the integration**, not the ERP itself.
- no real shop and no real ERP - ERP is simulated by database, the shop is replaced by sample publisher
- this is message based integration between shop and service
- service and ERP integration is database integration
- the shop publishes three events: product changed, stock level changed, order placed
- service repeats minimal needed amount of ERP business logic as it writes directly to DB 
- messages are delivered at least once; the transactional inbox makes sure each one takes effect only once, completely or not at all
- it is assumed that ERP offers no API or any other import mechanism

A real integration should first look for the vendor's API, import tables or stored procedures. Direct writes can break on an ERP upgrade.

### Database

MS SQL Server runs in docker with DbUp for migrations.
It has following tables:
- `TW_KART` - products
- `MAG_STAN` - stock levels
- `ZAM_NAG` - order headers
- `ZAM_POZ` - order items, one per row
- `MAG` - dictionary of warehouses, readonly for the service

Like in an old system, the names are cryptic, values are coded and there are no foreign keys.

The service also has tables of its own:
- `inbox` - processed messages
- `last_change` - `occurredAt` of the last change applied to each product and stock record. Older events are skipped to not overwrite more recent data

### What it is meant to show

- handling duplicate and out-of-order messages, a dead-letter queue, database outages
- explicit SQL and transactions on a schema the service does not control
- spec-driven work - numbered acceptance criteria, tests written first, decisions recorded as ADRs

## Running the project

Requires Docker and the .NET SDK version from `global.json`.

Start SQL Server and RabbitMQ:

```sh
cp .env.example .env
docker compose up -d
```

SQL Server listens on `localhost:1433` and RabbitMQ on `localhost:5672`. The RabbitMQ management UI is at <http://localhost:15672>, with the user and password from `.env`.

Build and test:

```sh
dotnet build
dotnet test
```

Give the Worker its connection settings once, with the passwords and RabbitMQ user from `.env`:

```sh
dotnet user-secrets set "ConnectionStrings:Erp" "Server=127.0.0.1,1433;Database=ErpSync;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True" --project src/ErpSync.Worker
dotnet user-secrets set "RabbitMq:Uri" "amqp://<RABBITMQ_USER>:<RABBITMQ_PASSWORD>@127.0.0.1:5672" --project src/ErpSync.Worker
```

Run the hosts in separate terminals. The Worker creates the database and applies the migrations when it starts.

```sh
dotnet run --project src/ErpSync.Worker
dotnet run --project src/ErpSync.Api
```

## Architecture

| Project | Responsibility |
|---------|----------------|
| `src/ErpSync.Contracts` | versioned message records, no dependencies |
| `src/ErpSync.Core` | mapping, report generation, ports |
| `src/ErpSync.Infrastructure` | Dapper, RabbitMQ.Client, inbox, DbUp scripts |
| `src/ErpSync.Worker` | host that consumes messages |
| `src/ErpSync.Api` | host that serves reports and sync status |
| `tests/*` | unit, integration, contract and architecture tests |

Planned message flow:

```mermaid
flowchart LR
    shop[Shop] -->|events| queue[(RabbitMQ)]
    queue --> worker{Worker}
    worker -->|valid and new| db[(ERP database)]
    db -->|committed| ack[Acknowledge]
    worker -->|duplicate or outdated| ack
    worker -->|malformed, invalid or unmappable| dlq[(Dead-letter queue)]
    worker -->|database unavailable, retry after a pause| queue
```

## Decisions

Architecture decision records live in [`docs/adr`](docs/adr).

- [ADR-000: Record architecture decisions](docs/adr/0000-record-architecture-decisions.md)
- [ADR-001: ORM choice for integration](docs/adr/0001-ORM-choice.md)
- [ADR-002: event consumer service](docs/adr/0002-messaging-library.md)
- [ADR-003: RabbitMQ topology](docs/adr/0003-rabbitmq-topology.md)
- [ADR-004: inbox for idempotent processing](docs/adr/0004-inbox.md)

## AI usage and quality tools

I use Claude Code on this project, with the rules in [`CLAUDE.md`](CLAUDE.md):

- requirements, plan, tests, code and review are done one stage at a time
- I approve the plan, review the tests before implementation and then the diff
- the agent may not change approved tests to make them pass, add packages without asking, or run git commands that change state
- a [hook](.claude/hooks/verify.sh) runs the build, format check and fast tests after it changes code

Agent settings are in [`.claude/`](.claude/), specs in [`docs/specs/`](docs/specs/).

Checks are run by a [pre-push git hook](.githooks/pre-push) which runs, before `git push`, the same script `.claude/hooks/verify.sh` that Claude runs on changes. To enable it run `git config core.hooksPath .githooks`.
[CI](.github/workflows/ci.yml) runs the build, format check and all tests on pull requests and on `main`.

## Known limitations

- Only the shop changes stock levels. A real ERP would often change them too, which would need synchronisation in both directions.
- Events dated in the future are not rejected. One wrong date makes the service silently skip later changes to that product or stock record until that date.
