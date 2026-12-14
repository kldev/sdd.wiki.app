---
title: Projects
summary: How the IT department runs its projects as specs - requirements first, then the design and the tasks.
tags: [overview, projects, sdd]
---

Every project starts as a spec on the Specs (SDD) screen, in this space. The specs of the current projects:

| Spec | Phase |
|---|---|
| SPEC-01 Applicant tracking system | Design |
| SPEC-02 Customer relationship management | Requirements, waiting for approval |
| SPEC-03 Mobile task app | Implementation |

## How a spec moves

1. Requirements - what the system must do, as numbered requirements (R1, R2…) with acceptance criteria (R1.1, R1.2…) in the WHEN … the system SHALL … style.
2. An approval of the requirements by the person who signs off the project; only then the spec moves to Design.
3. Design - architecture, data model, API and decisions, with a history of versions.
4. Tasks - work items on a board; each says which requirements it covers, its status, owner and estimate.
5. When an approved requirement changes, the spec gets a new version and the tasks covering it are marked for review.

A spec can be exported to Markdown (requirements.md, design.md, tasks.md) for a repository or an agent.

How we write the code behind these specs is in the [IT department wiki](/it/index.md).
