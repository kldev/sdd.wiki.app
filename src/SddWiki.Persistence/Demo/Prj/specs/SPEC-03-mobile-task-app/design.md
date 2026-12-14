---
title: "SPEC-03 Mobile task app: design"
summary: Architecture, offline sync, data model, API and decisions of the mobile task app.
tags: [spec, mobile, design]
---

How we build what [requirements.md](requirements.md) asks for. Work items are in [tasks.md](tasks.md).

## Architecture

- A React Native app (one code base for Android and iOS) with a local SQLite database on the device.
- A .NET 11 service `tasks-api` with PostgreSQL; the same service sends push notifications through Firebase Cloud Messaging and Apple Push Notification service.
- Sign-in with the company identity provider (OpenID Connect, authorization code flow with PKCE); the API accepts only its access tokens.
- The app talks to the API only through one sync endpoint plus sign-in and device registration - no screen calls the API directly.

## Offline sync

Every change on the device is written twice in one local transaction: to the task tables and to an outbox of
operations (`create`, `update`, `complete`, `delete`) with a client operation id and the device time.

- **Push:** when online, the app sends the outbox in order (R3.2). The server applies each operation once - the client operation id is the idempotency key, so a retry after a dropped connection is harmless.
- **Pull:** the app asks for all changes after the last server revision it has seen; every row on the server has a revision number from a global sequence.
- **Conflicts:** an `update` carries the revision the device last saw. If the server row has a newer revision, the operation is a conflict and the rule from R3.3 decides what happens.

## Data model (server)

| Table | Key columns | Notes |
|---|---|---|
| `lists` | `id`, `owner_id`, `name`, `revision` | |
| `list_members` | `list_id`, `user_id`, `can_edit` | R5.2 |
| `tasks` | `id`, `list_id`, `title`, `due_at`, `completed_at`, `position`, `assignee_id`, `revision`, `deleted_at` | soft delete, so other devices learn about it |
| `task_conflicts` | `task_id`, `user_id`, `theirs` (`jsonb`), `created_at` | the other version kept for the user to decide |
| `applied_operations` | `client_operation_id`, `user_id`, `applied_at` | idempotency |
| `devices` | `id`, `user_id`, `platform`, `push_token`, `notifications_on` | R4 |

## API

| Method and path | Requirement |
|---|---|
| `POST /api/sync` with `{ operations: [...], since: <revision> }`, returns applied ids, conflicts and changes | R1, R3 |
| `POST /api/devices`, `PUT /api/devices/{id}` | R4 |
| `POST /api/lists/{id}/invitations`, `POST /api/invitations/{id}/accept` | R5 |

## Decisions

- **SQLite plus an outbox instead of a sync framework.** We need one clear rule for conflicts and full control over it; the outbox is about 300 lines in the app.
- **Revisions from a global sequence, not timestamps.** Device clocks are wrong often enough to break "last change wins"; that was one reason R3.3 was revised.
- **Reminders are local notifications** scheduled on the device (R2.1), so they work offline; push is only for changes made by other people (R4).
- **Disabled accounts** (R6.2): the identity provider revokes refresh tokens; access tokens live 15 minutes and the API checks the account status at every sync.
