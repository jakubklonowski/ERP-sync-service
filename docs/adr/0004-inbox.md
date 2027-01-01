# ADR-004: inbox for idempotent processing

- Status: Accepted
- Date: 2027-01-01

## Context

RabbitMQ delivers a message at least once. If the worker writes the data and stops before the acknowledgement, the same message comes again.
The shop can also send a message again when it did not get a confirmation from the broker. Processing it twice must not change the data twice.

Considered options:
- no protection, only operations that can be safely repeated - enough for setting a stock quantity twice in a row, but a late duplicate would bring back an old value, and a repeated order would be reported as an error
- list of processed messages outside the ERP database, e.g. in Redis - fast, but it cannot be saved in one transaction with the data. A failure between the two writes loses the message or processes it twice
- inbox table in the ERP database - saved in the same transaction as the data, but adds our own table to that database

## Decision

Inbox table in the ERP database. For each message the worker opens one transaction, inserts the `messageId` into the inbox, writes the ERP data and commits. Either both are saved or neither is.

The `messageId` is the primary key so the database itself guarantees that it is saved only once. There is no `SELECT` before the insert, because two workers could both see no entry and both write the data. A duplicate key error on the insert means that the message was already processed.

Processing time is stored in UTC, because it is unambiguous. Polish local time is not - when the clocks go back from summer to winter time one hour occurs twice. Only the ERP columns use Polish local time, as the ERP requires it.

## Consequences

A message whose processing failed is not in the inbox, so it can be processed again: after a temporary error, or after someone fixes the cause and moves it from the DLQ back to the main queue.
Duplicates are recognised only by `messageId` so the shop has to keep the same one when it sends a message again.
The table grows with every message. Old entries will be deleted by a scheduled job after a time longer than any possible redelivery.
This works only as long as the data and the inbox can share one transaction. Writing to the ERP through an API would need a different solution.
