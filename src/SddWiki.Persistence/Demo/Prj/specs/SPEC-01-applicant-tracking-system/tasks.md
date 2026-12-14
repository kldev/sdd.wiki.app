---
title: "SPEC-01 Applicant tracking system: tasks"
summary: Work items for the applicant tracking system, with the requirements each one covers.
tags: [spec, ats, tasks]
---

Planned work for [requirements.md](requirements.md) following [design.md](design.md). Estimates are in hours of
focused work; owners pick tasks up once the design is approved.

| ID | Title | Covers | Status | Owner | Estimate | PR |
|----|-------|--------|--------|-------|----------|----|
| T1 | Service skeleton, database and openings CRUD | R1 | Todo | @tsilva | 16h | - |
| T2 | Careers page: list openings and the apply form | R1, R2 | Todo | @pnair | 24h | - |
| T3 | Applications with CV upload, virus scan and duplicate check | R2 | Todo | @tsilva | 20h | - |
| T4 | Pipeline stages per opening and moving candidates | R3 | Todo | @lfischer | 16h | - |
| T5 | Scorecards with hidden feedback until own submission | R4 | Todo | @tsilva | 16h | - |
| T6 | Message templates, outbox worker and candidate timeline | R5 | Todo | @lfischer | 20h | - |
| T7 | Retention CronJob, deletion on request and CV access log | R6 | Todo | @tsilva | 24h | - |
| T8 | Helm chart, dashboards and alerts | R1, R2, R6 | Todo | @lfischer | 12h | - |
