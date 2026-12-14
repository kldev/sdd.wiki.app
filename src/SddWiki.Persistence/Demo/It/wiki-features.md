---
title: Wiki features - test page
summary: Everything the page renderer draws, in one place - use it to check a change to the renderer or to copy syntax.
tags: [wiki, markdown, test]
---

This page shows each piece of Markdown the wiki draws, and Mermaid diagrams of several kinds. Open it after a change to
the renderer: if something below looks wrong, the change broke it. The source is in the editor (Edit) - copy from there.

## Text

A paragraph is plain lines; lines next to each other join into one paragraph. Inside text: `inline code`,
**bold text**, a link to another page of this space - [IT department wiki](index.md) - a link with the space in it -
[PostgreSQL conventions](/it/database/postgresql.md) - and a link out: [Mermaid documentation](https://mermaid.js.org).

> A note: a line starting with "> " becomes a highlighted box. Use it for warnings and tips.

### A third-level heading

Second-level headings (`##`) are listed under "On this page"; third-level ones (`###`) are not.

## Lists

- A bullet list item
- Another item with `code` and **bold**
- A third one with a [link](kubernetes/basics.md)

1. First numbered step
2. Second step
3. Third step

## Tables

| Feature | Syntax | Drawn as |
|---|---|---|
| Heading | `## Title`, `### Title` | section headings with anchors |
| Bold | `**text**` | **text** |
| Inline code | text between backticks | `code` |
| Link | text in square brackets, then the address in round brackets | [a link](index.md) |
| Note | `> text` | a highlighted box |
| Code block | three backticks and a language | a code box |
| Diagram | a code block with the language `mermaid` | a diagram you can enlarge |

| Service | CPU request | Memory limit | Replicas |
|---|---|---|---|
| careers-api | 100m | 256Mi | 2 |
| ats-api | 250m | 512Mi | 3 |
| ats-worker | 100m | 384Mi | 1 |

## Code

```bash
kubectl -n ats get pods -l app=ats-api
helm upgrade --install ats-api ./chart -f values-prod.yaml
```

```csharp
public sealed record CandidateApplied(Guid CandidateId, Guid JobId, DateTimeOffset At);
```

```sql
select c.name, count(o.id) as orders
from customers c
left join orders o on o.customer_id = c.id
group by c.name;
```

## Diagrams

Every diagram has an enlarge button in its corner (or click it): the big view zooms with the wheel and moves by dragging.

### Flowchart

```mermaid
flowchart LR
    Write[Write the page] --> Note[Say what changed]
    Note --> Save{Save}
    Save -->|new version| History[(History)]
    Save -->|someone saved first| Merge[Read again and merge]
    Merge --> Save
```

### Sequence

```mermaid
sequenceDiagram
    actor Candidate
    participant Careers as Careers API
    participant Bus as RabbitMQ
    participant ATS as ATS API
    Candidate->>Careers: Send the application
    Careers->>Bus: CandidateApplied
    Bus->>ATS: deliver
    ATS-->>Bus: ack
```

### State

```mermaid
stateDiagram-v2
    [*] --> Requirements
    Requirements --> Design: approved
    Design --> Tasks: approved
    Tasks --> Implementation
    Implementation --> Done
    Design --> Requirements: changed
```

### Entities

```mermaid
erDiagram
    SPACE ||--o{ PAGE : holds
    PAGE ||--o{ PAGE_VERSION : keeps
    PAGE ||--o{ PAGE_COMMENT : has
    USER ||--o{ PAGE_VERSION : writes
```

### Pie chart

```mermaid
pie title Pages per topic
    "Kubernetes" : 7
    "Databases" : 4
    "Architecture" : 4
    ".NET" : 2
    "Front end" : 1
```

### Bar chart

```mermaid
xychart-beta
    title "Deployments per month"
    x-axis [Jul, Aug, Sep, Oct, Nov, Dec]
    y-axis "Deployments" 0 --> 60
    bar [22, 28, 35, 31, 44, 51]
    line [22, 28, 35, 31, 44, 51]
```

### Timeline (Gantt)

```mermaid
gantt
    title Moving the ATS database to its own server
    dateFormat YYYY-MM-DD
    section Prepare
    New server and PgBouncer :a1, 2026-01-05, 5d
    Logical replication      :a2, after a1, 3d
    section Switch
    Freeze writes and switch :b1, after a2, 1d
    Watch and clean up       :b2, after b1, 4d
```

## Not drawn

These stay plain text on purpose (the renderer is small and never injects HTML): a single `#` heading (the title comes
from the front matter), italics with one star or underscore, images, nested lists, task lists, and raw HTML.
