---
title: "SPEC-01 Applicant tracking system: design"
summary: Architecture, data model, API and the decisions behind the applicant tracking system.
tags: [spec, ats, design]
---

How we build what [requirements.md](requirements.md) asks for. Work items are in [tasks.md](tasks.md).

## Architecture

- One .NET 11 service `ats-api` (ASP.NET Core minimal API, vertical slices) with a PostgreSQL database `ats`, behind PgBouncer like every service.
- The careers page is a public route of the existing company web front end (TanStack Start, server-rendered); it calls two public endpoints only: list openings and apply.
- The recruiter and hiring team screens are a separate internal front end behind company single sign-on.
- CV files go to object storage (S3-compatible bucket `ats-cv`), never into the database; the database keeps the key and a SHA-256 of the file.
- E-mails go through the company mail relay from a background worker that reads an outbox table, so a failed send never rolls back an application.

## Data model

| Table | Key columns | Notes |
|---|---|---|
| `openings` | `id`, `title`, `department`, `location`, `status` (`draft`, `published`, `closed`), `closed_at` | `closed_at` drives retention (R6.1) |
| `pipeline_stages` | `id`, `opening_id`, `name`, `position`, `kind` | `kind` marks the special stages Applied, Hired and Rejected |
| `candidates` | `id`, `name`, `email`, `consent_until` | one row per person; `email` unique in lower case |
| `applications` | `id`, `opening_id`, `candidate_id`, `stage_id`, `cv_key`, `rejection_reason` | unique (`opening_id`, `candidate_id`) for R2.2 |
| `stage_moves` | `application_id`, `from_stage_id`, `to_stage_id`, `moved_by`, `moved_at` | history for R3.2; kept after anonymisation |
| `scorecards` | `id`, `application_id`, `interviewer_id`, `ratings` (`jsonb`), `recommendation`, `submitted_at` | |
| `messages` | `id`, `application_id`, `template_id`, `body`, `sent_by`, `sent_at` | the candidate timeline (R5.1) |
| `cv_access_log` | `application_id`, `user_id`, `action`, `at` | R6.3; append-only |
| `outbox` | `id`, `kind`, `payload`, `sent_at` | e-mails to send |

## API

| Method and path | Who | Requirement |
|---|---|---|
| `GET /api/public/openings` | anyone | R1.2 |
| `POST /api/public/openings/{id}/applications` | anyone (multipart: form + CV) | R2 |
| `POST /api/openings`, `PUT /api/openings/{id}`, `POST /api/openings/{id}/publish`, `POST /api/openings/{id}/close` | recruiter | R1 |
| `POST /api/applications/{id}/move` | hiring team | R3 |
| `POST /api/applications/{id}/scorecards`, `GET /api/applications/{id}/scorecards` | interviewer | R4 |
| `POST /api/applications/{id}/messages` | recruiter | R5 |
| `GET /api/applications/{id}/cv` | hiring team, logged | R6.3 |
| `DELETE /api/candidates/{id}` | recruiter | R6.2 |

Errors are `application/problem+json` with a code per rule, for example `application.duplicate` (R2.2) or `stage.reason_required` (R3.3).

## Decisions

- **No candidate accounts.** Applying must take two minutes; a candidate who wants to update an application replies to the confirmation e-mail. Accounts can come later without changing the model.
- **Scorecard visibility is enforced in the API, not only hidden in the UI** (R4.2): the list endpoint returns other interviewers' scorecards only after the caller has submitted their own.
- **Retention runs as a nightly CronJob** that deletes CV objects first and personal columns second, then writes an anonymised marker; it is idempotent, so a failed night is simply repeated (R6.1).
- **Stage moves are history, not state only.** `applications.stage_id` is the current stage for fast lists; `stage_moves` is the record that survives anonymisation (R6.2).
- **Virus scanning of CVs** happens before the file is linked to the application; an infected file fails the upload with a clear message.

## Open questions

- Which rejection reasons go into the fixed list (R3.3) - HR to provide.
- Whether hiring managers may see salary expectations, or only recruiters.
