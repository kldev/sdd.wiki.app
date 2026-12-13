---
title: How we work with SDD
author: 2
updated: 2026-12-09T15:20
version: 9
tags: sdd, process, specs
summary: Spec-driven development - requirements, design and tasks as Markdown files reviewed like code.
---
## Three files per spec

Each spec is a folder in a project space, for example `specs/SPEC-07-courier-route/`:

| File | Who writes it | Approved by |
| --- | --- | --- |
| `requirements.md` | analyst with the client | client |
| `design.md` | tech lead | architect |
| `tasks.md` | team | tech lead |

## Requirements

Write user stories with acceptance criteria in EARS style:

~~~text
WHEN the courier opens the app on a working day,
the system SHALL show today's stops in order.
~~~

Each requirement gets an id (`R1`, `R1.2`). Tasks and tests refer to these ids.

## Changes after approval

A change to an approved requirement bumps the spec version and marks the requirement
as **Changed**. Tasks linked to it go back to review.

> Do not edit an approved spec silently - the history shows every change and who made it.
