---
title: Careers site and ATS
summary: Two separate projects in the recruitment group - the public careers site and the ATS for recruiters - their data and how a new application reaches the ATS through the CandidateApplied event.
tags: [architecture, events, ats, careers]
---

The recruitment group has two projects. They are built, deployed and versioned separately, by the same team or by two
teams; the only contract between them is the [CandidateApplied event](events.md).

| | Careers site | ATS |
|---|---|---|
| Who uses it | Candidates, anonymous | Recruiters and hiring managers, signed in |
| Repository | `careers` | `ats` |
| Front end | Careers web, TanStack Start with SSR (pages must be indexed by search engines) | ATS web, React SPA behind sign-in |
| API | Careers API, .NET | ATS API, .NET |
| Background work | Outbox relay inside the Careers API | ATS consumer, a .NET worker |
| Database | `careers` on pg-main | `ats` on pg-main |
| Address | `careers.acme-dev.example` | `ats.acme-dev.example` |

## What each one owns

The careers site keeps what a candidate sends, as sent. The ATS keeps its own candidate record, built from the event
and then changed by recruiters. There are no foreign keys between the two databases: the ATS stores the application id
from the event as a plain value.

```mermaid
erDiagram
    JOB_POSTING ||--o{ APPLICATION : receives
    APPLICATION ||--o{ OUTBOX_MESSAGE : "published as"
    JOB_POSTING {
        uuid id PK
        text title
        text location
        timestamptz published_at
    }
    APPLICATION {
        uuid id PK
        uuid job_posting_id FK
        text first_name
        text last_name
        text email
        text cv_file_key
        timestamptz submitted_at
    }
    OUTBOX_MESSAGE {
        uuid id PK
        text type
        jsonb payload
        timestamptz created_at
        timestamptz published_at
    }
```

```mermaid
erDiagram
    CANDIDATE ||--o{ PIPELINE_ENTRY : "is in"
    OPENING ||--o{ PIPELINE_ENTRY : has
    PIPELINE_ENTRY ||--o{ INTERVIEW : schedules
    CANDIDATE {
        uuid id PK
        text email
        text full_name
    }
    OPENING {
        uuid id PK
        uuid job_posting_id
        text title
    }
    PIPELINE_ENTRY {
        uuid id PK
        uuid application_id
        text stage
        timestamptz entered_at
    }
    INTERVIEW {
        uuid id PK
        timestamptz starts_at
        text kind
    }
    PROCESSED_MESSAGE {
        uuid message_id PK
        timestamptz processed_at
    }
```

The first diagram is the `careers` database, the second the `ats` database. `job_posting_id` and `application_id` in
the ATS are copies of ids from the careers site, not foreign keys.

## The path of one application

```mermaid
sequenceDiagram
    autonumber
    actor C as Candidate
    participant CW as Careers web
    participant CA as Careers API
    participant CDB as careers database
    participant MQ as RabbitMQ
    participant AC as ATS consumer
    participant ADB as ats database
    actor R as Recruiter

    C->>CW: Fills in the form and attaches a CV
    CW->>CA: POST /applications
    CA->>CDB: INSERT application and outbox message in one transaction
    CA-->>CW: 201 Created
    CW-->>C: Thank you page
    loop every second
        CA->>CDB: Read unpublished outbox messages
        CA->>MQ: Publish CandidateApplied v1
        CA->>CDB: Mark the message published
    end
    MQ->>AC: Deliver to queue ats.candidate-applied
    AC->>ADB: Insert processed message id and candidate in one transaction
    AC-->>MQ: Ack
    R->>ADB: Opens the ATS and sees the new candidate in Applied
```

- **The candidate never waits for the ATS.** The form succeeds when the careers database has the application; if the ATS or RabbitMQ is down, the event waits in the outbox.
- **Nothing is lost between the two steps.** The application and its outbox message are written in one transaction, so either both exist or neither does.
- **Twice is the same as once.** RabbitMQ may deliver the same message again; the consumer stores the message id first and skips ids it has seen.
- **The CV stays where it is.** The event carries the file key in object storage, not the file; the ATS reads the file when a recruiter opens it.

## What is not allowed

- The ATS reading the `careers` database "just for the job title". Put the title into the event, or into a separate JobPublished event.
- The Careers API calling the ATS API when a form is sent. That would make the public form fail whenever the ATS is down.
- One shared `recruitment` database for both, "because it is the same server". The server is shared, the databases are not - see [One PostgreSQL server](postgresql-one-server.md).
