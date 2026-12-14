---
title: IT department wiki
summary: Where to find how we write, ship and run software - start here.
tags: [overview, onboarding]
---

This space is the shared memory of the internal IT department: how we write code, store data, package it and how it runs
in our Kubernetes clusters. Pages are plain Markdown; anyone in the department can read them, editors keep them current.

## Where to start

| You want to… | Read |
|---|---|
| Write C# the way the team does | [C# conventions](dotnet/csharp-conventions.md) |
| Pick a .NET version or upgrade a service | [.NET 10 and 11](dotnet/dotnet-10-and-11.md) |
| Understand what runs in the cluster | [Kubernetes basics](kubernetes/basics.md) |
| Ship a service with a chart | [Helm charts](kubernetes/helm-charts.md) |
| Choose CPU and memory for a container | [Requests and limits](kubernetes/requests-and-limits.md) |
| Copy a working pod spec | [Pod examples per runtime](kubernetes/pod-examples/index.md) |
| Design tables, indexes and migrations | [PostgreSQL](database/postgresql.md) |
| Connect many pods to one database | [PgBouncer](database/pgbouncer.md) |
| Keep tenants apart in one database | [Row-level security](database/row-level-security.md) |
| Write joins that return what you expect | [SQL joins with examples](database/sql-joins.md) |
| Start a new web front end | [React + TanStack Start (SSR)](frontend/tanstack-start-ssr.md) |
| See how our applications talk to each other | [Application group architecture](architecture/index.md) |
| See what a page can show (tables, code, diagrams) | [Wiki features - test page](wiki-features.md) |

## How we keep this space useful

- **One topic per page.** Link to other pages instead of copying them; a broken link shows up under Broken links on the page.
- **Every save has a note.** Say what changed and why, so the history reads like a changelog.
- **Examples must run.** Manifests and commands here are copied into real repositories - test them before you save.
- **Owners.** The last editor of a page answers questions about it; when you leave a team, hand your pages over.

## Who is who

- **Priya Nair** - platform lead, space admin.
- **Tomás Silva** - .NET services and the worker platform.
- **Lena Fischer** - Kubernetes, Helm and the clusters.
- **Sam Okafor** - support; reads and reports what is unclear.
