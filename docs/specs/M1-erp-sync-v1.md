# M1: Sync MVP

## Goal
Consume v1 events and write them into the legacy ERP schema exactly once.

## Scope / Non-goals
- In:
  - consume `product.upserted.v1`, `stock.changed.v1` and `order.placed.v1` from RabbitMQ
  - write them into `TW_KART`, `MAG_STAN`, `ZAM_NAG` and `ZAM_POZ`
  - map VAT rates to legacy codes
  - ignore messages that were already processed
  - skip events older than the data already applied
  - send malformed, invalid or unmappable messages to the DLQ
  - finish the current message on shutdown
- Out:
  - retries with increasing delay and a maximum number of attempts
  - XML sales report and HTTP API
  - connecting the real shop; messages come from tests and a sample publisher
  - changing or cancelling an existing order
  - sending data from the ERP back to the shop

## Contracts & data
ERP DB tables: `TW_KART`, `MAG_STAN`, `ZAM_NAG`, `ZAM_POZ`, and a list of warehouses.

The service also keeps its own tables: an inbox of processed `messageId`s and the last applied `occurredAt` per record.

Events carry business values, never ERP codes.

VAT rates map to legacy codes as below, ignoring letter case. Any other value has no legacy code.

| `vatRate` | Legacy code |
|-----------|-------------|
| `23`      | `A`         |
| `8`       | `B`         |
| `5`       | `C`         |
| `0`       | `D`         |
| `zw`      | `E`         |

An order is created with the status `new`, stored in `zn_Status` as `N`.
The event has no separate order date so `zn_Data` is its `occurredAt` in Polish local time (`Europe/Warsaw`), as the ERP works in local time.

`occurredAt` may have any UTC offset, but it must have one. Without it the service would have to guess the time zone, and a wrong guess would silently write a wrong date to the ERP.
Assuming Polish time is not safe either: when the clocks go back in October, one hour occurs twice. Such a message is rejected, so the error is visible in the DLQ and nothing is lost.

## Acceptance criteria
- AC-1.1 Given a `product.upserted.v1` event when the product does not exist then it is inserted into `TW_KART`
- AC-1.2 Given a `product.upserted.v1` event when the product already exists in `TW_KART` then it is updated
- AC-1.3 Given a `stock.changed.v1` event when a stock row for the product and warehouse exists then its quantity is set to the quantity in the event
- AC-1.4 Given a `stock.changed.v1` event when no stock row for the product and warehouse exists then one is created with the quantity in the event
- AC-1.5 Given a message when its `messageId` was already processed then it has no additional business effect and is acknowledged
- AC-1.6 Given an `order.placed.v1` event when writing any `ZAM_NAG` or `ZAM_POZ` row fails then the whole transaction fails and no partial order is created
- AC-1.7 Given an `order.placed.v1` event when all `ZAM_NAG` and `ZAM_POZ` rows are written then the transaction commits and the whole order is created
- AC-1.8 Given an event with a VAT rate that has no legacy code when it is processed then nothing is written and the message goes to the DLQ
- AC-1.9 Given an event with a VAT rate that has a legacy code when it is processed then that code is written
- AC-1.10 Given a message when it is processed then it is acknowledged only after the database transaction commits
- AC-1.11 Given a malformed message when it is received then it goes to the DLQ and its AMQP `messageId` is logged
- AC-1.12 Given a malformed message when it is received then the consumer keeps running without an unhandled exception
- AC-1.13 Given a shutdown signal when the worker is handling a message then it finishes that message, starts no new one and shuts down
- AC-1.14 Given a valid event when the database is unavailable then the message is not lost or dead-lettered, and it is processed once the database is back
- AC-1.15 Given a `stock.changed.v1` or `product.upserted.v1` event when its `occurredAt` is older than the last applied change to the same record then nothing changes and the message is acknowledged
- AC-1.16 Given an `order.placed.v1` event when an order with the same order number was already created by a message with a different `messageId` then nothing is written and the message goes to the DLQ
- AC-1.17 Given an `order.placed.v1` event when it contains an order status then that status is ignored and the order is created as `new`
- AC-1.18 Given a `stock.changed.v1` or `order.placed.v1` event when it refers to a product or warehouse that is not in the ERP database then nothing is written and the message goes to the DLQ
- AC-1.19 Given a well-formed message when a required field is missing or a quantity is negative then nothing is written and the message goes to the DLQ
- AC-1.20 Given an `order.placed.v1` event when the order is created then its `zn_Data` is the event's `occurredAt` in Polish local time, both in winter and in summer
- AC-1.21 Given a well-formed message when its `occurredAt` has no UTC offset then nothing is written and the message goes to the DLQ

## Constraints
Adhere to ADR-001 and ADR-002.

Temporary errors: the message goes back to the queue after a short fixed pause.
Permanent errors: the message goes to the DLQ.

An outdated event is skipped and acknowledged even if it could not be written to the ERP because of business logic e.g. because its VAT rate has no legacy code.
This does not apply to messages rejected by AC-1.11, AC-1.19 or AC-1.21: they go to the DLQ regardless of their age.

The worker ignores unknown fields. JSON Schemas are checked in contract tests, not by the worker.

## Verification
Unit tests for mapping and integration tests for SQL and RabbitMQ.

## Open questions
None.
