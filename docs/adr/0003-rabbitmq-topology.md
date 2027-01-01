# ADR-003: RabbitMQ topology

- Status: Accepted
- Date: 2027-01-01

## Context

The shop publishes events that the service must not lose: an order has to reach the ERP database or the dead-letter queue (DLQ).
When the database is unavailable, a message has to come back to the queue after a short fixed pause, for as long as the outage lasts.

Three things have to be decided: the type of the queues, where the queue settings are kept and where the names are kept.

Queue types:
- classic - a single copy on one node, lowest latency, no built-in pause before a message is delivered again
- quorum - replicated, built for data that must not be lost. Has a built-in delayed retry, a limit of failed deliveries and safe (`at-least-once`) dead-lettering
- stream - an append-only log, reading does not remove a message. Meant for many readers and for reading history again

Queue settings (dead-letter exchange, pause before retry):
- arguments in the code that declares the queue - work without any broker setup, but changing them means deleting the queue and creating it again
- broker policy - set outside the application and can be changed on a running queue. RabbitMQ documentation recommends it

## Decision

Main queue and DLQ are quorum queues. Each event is handled once and then removed, so a stream does not fit. A classic queue would need the pause and the protection against failing messages written by hand.

The application declares exchanges, queues and bindings. Dead-lettering and the retry pause are set by a broker policy kept in the repository as a definitions file. The queue type stays in the code, because a policy cannot set it.

Names of exchanges and queues are constants in the code, not configuration. They are the same in every environment and the exchange name is part of the agreement with the shop. As configuration, a typo on one side would silently send messages to a place nobody reads. Only the broker address is configured.

## Consequences

The policy has to be imported after the broker starts. Importing it during the first start would skip creating the default user.
Without the policy rejected messages are lost and the application does not notice it. Integration tests use the same definitions file, but they do not check whether it was imported on a given broker.
After a temporary error the consumer has to return the message with `basic.nack`. `basic.reject` and a lost connection count towards the limit of 20 failed deliveries, after which the message goes to the DLQ. `basic.nack` does not count since RabbitMQ 4.3, so older versions must not be used.

There is one broker node in this project so replication gives nothing here but it would in a production cluster.
In production the policy would be applied by the deployment pipeline which would stop the release if that failed, and missing policies and messages in the DLQ would raise an alert. The broker would be a cluster of at least three nodes.
