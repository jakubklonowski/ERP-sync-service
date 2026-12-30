# ADR-002: event consumer service

- Status: Accepted
- Date: 2026-12-30

## Context

The service consumes events from RabbitMQ and has to control when a message is acknowledged, returned to the queue or sent to the DLQ.
The message format is our own contract, so that a shop written in PHP can publish it easily.

I considered two options:
- RabbitMQ.Client - free, low-level client. Full control of queues and acknowledgements. Programmer writes consumer, retries, inbox and error handling. It has no message format of its own.
- MassTransit - a higher-level library built on top of RabbitMQ.Client. Programmer only writes the message handler while queues, acknowledgements, retries, error queue and inbox are ready-made. It uses its own message envelope by default which a PHP producer would have to follow. v9 needs a commercial licence, v8 is free but its maintenance is only promised until the end of 2026.

Both work with RabbitMQ asynchronously, support acknowledgements and dead-letter queues, and have to be checked with integration tests against a real broker.

## Decision

RabbitMQ.Client is chosen. It is free, gives full control over acknowledgements and queues, and keeps the message format our own.

Although MassTransit would save a lot of code, v9 costs money. A new project should not start on v8 which can soon have no maintenance.

## Consequences

Add NuGet package RabbitMQ.Client.
I write the consumer (prefetch, acknowledgements, graceful shutdown), queues with the DLQ, inbox and error handling myself.
Behaviour against a real broker has to be checked with integration tests.
