---
title: Projects
summary: Specs of the projects the IT department is building - one folder per spec under specs/.
tags: [overview, projects, sdd]
---

Every project starts as a spec: a folder `specs/SPEC-NN-name/` with three pages. The Specs (SDD) screen reads them and
tracks the phase, approvals and progress.

| Spec | Phase | Start here |
|---|---|---|
| SPEC-01 Applicant tracking system | Design | [requirements](specs/SPEC-01-applicant-tracking-system/requirements.md) |
| SPEC-02 Customer relationship management | Requirements, waiting for approval | [requirements](specs/SPEC-02-customer-relationship-management/requirements.md) |
| SPEC-03 Mobile task app | Implementation | [requirements](specs/SPEC-03-mobile-task-app/requirements.md) |

## How a spec moves

1. requirements.md - what the system must do, as numbered requirements (R1, R1.1…) with WHEN … the system SHALL … criteria.
2. An approval of the requirements by the person who signs off the project; only then the spec moves to Design.
3. design.md - architecture, data model, API and decisions.
4. tasks.md - a table of work items; each says which requirements it covers, its status, owner and estimate.
5. When an approved requirement changes, the spec gets a new version and the tasks covering it are marked for review.

How we write the code behind these specs is in the [IT department wiki](/it/index.md).
