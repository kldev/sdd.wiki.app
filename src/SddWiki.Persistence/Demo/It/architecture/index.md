---
title: Application group architecture
summary: How a group of our applications fits together - each app owns its API, front end and database, apps talk through events, all databases on one PostgreSQL server for now.
tags: [architecture, events, postgresql, overview]
---

Most of what we build is a small group of applications that serve one business area. Each application is a separate
project with its own repository, API, web front end and database. They do not call each other's databases; they tell
each other what happened through events. This page is the map; the pages below go into each part.

## The rules

1. **One application, one database.** An application reads and writes only its own database. No query, view or foreign key crosses to another application's database.
2. **Facts travel as events.** When something happens that another application cares about, the owner publishes an event. The other application keeps its own copy of what it needs.
3. **The API is the only door.** A front end talks only to its own API. Another application never calls an API to read data it could have received as an event; synchronous calls are for commands a user is waiting for.
4. **One PostgreSQL server today, many tomorrow.** All databases of the group live on one server to keep costs and operations small. Nothing in the code may assume that, so a database can move to its own server without a code change.

## The example: careers site and ATS

The recruitment group is the example used across these pages: a public careers site where people apply for jobs, and
the applicant tracking system (ATS) where recruiters work with the candidates.

```mermaid
flowchart LR
    candidate([Candidate]) --> careersWeb
    recruiter([Recruiter]) --> atsWeb

    subgraph careers ["Careers site - project careers"]
        careersWeb["Careers web<br/>TanStack Start SSR"] --> careersApi["Careers API<br/>.NET"]
    end

    subgraph ats ["ATS - project ats"]
        atsWeb["ATS web<br/>React SPA"] --> atsApi["ATS API<br/>.NET"]
        atsWorker["ATS consumer<br/>.NET worker"]
    end

    subgraph shared ["Shared infrastructure"]
        broker{{"RabbitMQ<br/>exchange careers.events"}}
        subgraph pg ["PostgreSQL server pg-main"]
            careersDb[("database careers")]
            atsDb[("database ats")]
        end
    end

    careersApi --> careersDb
    careersApi -- "CandidateApplied" --> broker
    broker --> atsWorker
    atsWorker --> atsDb
    atsApi --> atsDb
```

- The **careers site** owns jobs as they are published and the applications people send. It knows nothing about interviews or offers.
- The **ATS** owns candidates, their pipeline, interviews and decisions. It learns about a new application only from the event.
- The two share the PostgreSQL server and the message broker, nothing else.

## Pages

| Page | What it covers |
|---|---|
| [Careers site and ATS](ats-and-careers.md) | The two projects, their data, and the path of one application from the form to the recruiter |
| [Events between applications](events.md) | The outbox, RabbitMQ topology, event contracts, retries and idempotent consumers |
| [One PostgreSQL server, separate databases](postgresql-one-server.md) | Databases, roles and connections today, and how to move a database to its own server later |

Related: [PostgreSQL conventions](../database/postgresql.md), [PgBouncer](../database/pgbouncer.md),
[Pod example: queue worker](../kubernetes/pod-examples/worker.md).
