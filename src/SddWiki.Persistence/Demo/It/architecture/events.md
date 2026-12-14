---
title: Events between applications
summary: How one application tells another what happened - transactional outbox, RabbitMQ exchanges and queues, the event contract, versions, retries and idempotent consumers, on the CandidateApplied example.
tags: [architecture, events, rabbitmq, outbox]
---

Applications in a group do not share databases, so they share facts: "a candidate applied", "a job was closed". The
owner of the fact publishes an event; any application that cares subscribes. This page is how we do it so that no event
is lost and none is handled twice. The example is the [careers site and the ATS](ats-and-careers.md).

## Topology

```mermaid
flowchart LR
    subgraph careers ["Careers API"]
        tx["Transaction:<br/>application + outbox row"] --> outbox[("outbox_message")]
        relay["Outbox relay"] --> outbox
    end
    relay -- "routing key candidate.applied.v1" --> exchange{{"exchange careers.events<br/>topic"}}
    exchange -- "candidate.applied.*" --> queue[["queue ats.candidate-applied<br/>quorum"]]
    queue --> consumer["ATS consumer"]
    consumer -- "rejected after 5 tries" --> dlx{{"exchange ats.dlx"}}
    dlx --> dead[["queue ats.candidate-applied.dead"]]
```

- **One exchange per publishing application** (`careers.events`, type topic). The publisher does not know who listens.
- **One queue per consumer and event** (`ats.candidate-applied`), owned and declared by the consumer, bound with a routing key pattern. A second consumer, for example reporting, gets its own queue and its own copy.
- **Quorum queues** for everything that must survive a broker restart.
- **A dead-letter queue per queue.** A message that fails five times goes there and raises an alert; someone looks at it, fixes the cause and moves it back.

## The contract

An event is a fact in the past tense, with what a consumer needs to act without calling back. It is JSON, and the
envelope is the same for every event.

```json
{
  "id": "0193d7a2-5b1e-7c4a-9f00-3f1c2b7e8a10",
  "type": "careers.candidate-applied",
  "version": 1,
  "occurredAt": "2026-12-14T09:41:07Z",
  "data": {
    "applicationId": "0193d7a2-5a90-7e11-8b2d-6c0f4e1a9b55",
    "jobPostingId": "0193c1f0-1d22-7a3b-a4e5-0b9c8d7e6f01",
    "jobTitle": "Backend developer (.NET)",
    "firstName": "Alex",
    "lastName": "Rivera",
    "email": "alex.rivera@acme-dev.example",
    "cvFileKey": "applications/0193d7a2-5a90/cv.pdf"
  }
}
```

- **`id` is the message id**, used by consumers to skip duplicates. It is created with the outbox row, so a retry of the relay sends the same id.
- **Personal data only as much as needed.** The ATS needs the name and e-mail to create a candidate; the CV stays in object storage and travels as a key.
- **Versions.** Adding a field is not a new version: consumers ignore what they do not know. Removing or changing the meaning of a field is a new version: the publisher sends v1 and v2 side by side (routing keys `candidate.applied.v1` and `.v2`) until every consumer has moved, then stops v1.
- **The contract lives with the publisher**, in its repository, with an example message that its tests check.

## Publishing: the transactional outbox

Writing to the database and publishing to RabbitMQ cannot be one transaction. So the API writes the event into its own
database, in the same transaction as the change, and a relay publishes it afterwards.

```sql
create table outbox_message (
    id           uuid primary key,
    type         text not null,
    routing_key  text not null,
    payload      jsonb not null,
    created_at   timestamptz not null default now(),
    published_at timestamptz,
    attempts     int not null default 0
);
create index outbox_message_unpublished on outbox_message (created_at) where published_at is null;
```

The relay runs in the Careers API, in every replica:

1. In a transaction, `select … from outbox_message where published_at is null order by created_at limit 100 for update skip locked` - two replicas never take the same rows.
2. Publish each message with publisher confirms and `message_id` set to the row's id.
3. After the broker confirms, set `published_at`; commit.
4. A message that cannot be published increases `attempts` and is tried again on the next round; rows published more than 7 days ago are deleted by a nightly job.

If the relay dies between steps 2 and 3, the message is published again on restart. That is why consumers must be
idempotent.

```mermaid
stateDiagram-v2
    [*] --> Pending: saved with the change
    Pending --> Pending: broker down, attempts + 1
    Pending --> Published: broker confirmed
    Published --> [*]: deleted after 7 days
```

## Consuming: idempotent, then acknowledged

The ATS consumer handles each delivery in one transaction in the `ats` database:

```sql
insert into processed_message (message_id, processed_at)
values (@id, now())
on conflict (message_id) do nothing;
-- 0 rows: seen before, skip the work and ack
-- 1 row: create the candidate and the pipeline entry, then commit and ack
```

- **Ack after commit**, never before. A crash before the ack means the message comes again, and the table above makes the second time a no-op.
- **Prefetch 20** per consumer instance; scale by adding replicas, see [Pod example: queue worker](../kubernetes/pod-examples/worker.md).
- **Retries with a delay.** A failure is retried with back-off (1 s, 5 s, 30 s, 2 min, 10 min); after the fifth it goes to the dead-letter queue. A message that can never succeed, such as invalid JSON, goes there at once.
- **Order is not guaranteed.** Design handlers so that two events for the same candidate can arrive in either order, for example by comparing `occurredAt` before overwriting.

## Checklist for a new event

- The name is a past-tense fact the publisher owns, such as `careers.candidate-applied`.
- The publisher writes it through the outbox, in the same transaction as the change.
- The data is enough to act on without calling the publisher back, and no more.
- The consumer declares its own queue, its dead-letter queue and an alert on it.
- The consumer skips message ids it has seen; a test sends the same message twice.
