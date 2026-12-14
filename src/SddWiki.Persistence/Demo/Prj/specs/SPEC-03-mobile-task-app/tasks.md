---
title: "SPEC-03 Mobile task app: tasks"
summary: Work items for the mobile task app and where each one stands.
tags: [spec, mobile, tasks]
---

Work for [requirements.md](requirements.md) following [design.md](design.md). Update the status here when a pull
request is opened or merged - the spec screen reads it from this table.

| ID | Title | Covers | Status | Owner | Estimate | PR |
|----|-------|--------|--------|-------|----------|----|
| T1 | App skeleton, navigation and local SQLite schema | R1 | Done | @pnair | 16h | #12 |
| T2 | Lists and tasks screens, reordering | R1 | Done | @pnair | 24h | #15 |
| T3 | Company sign-in with PKCE and token refresh | R6 | Done | @tsilva | 16h | #18 |
| T4 | Outbox and the sync endpoint with idempotent operations | R3 | Done | @tsilva | 32h | #21 |
| T5 | Conflict handling in sync | R3 | Review | @tsilva | 16h | #27 |
| T6 | Local reminders and the Today view | R2 | In progress | @pnair | 12h | - |
| T7 | Device registration and push for assignments | R4 | In progress | @lfischer | 20h | - |
| T8 | Shared lists, invitations and member rights | R5 | Todo | @lfischer | 24h | - |
| T9 | Sign out disabled accounts within an hour | R6 | Todo | @tsilva | 8h | - |
| T10 | Store releases: signing, build pipeline and staged rollout | R1, R6 | Todo | @lfischer | 16h | - |
