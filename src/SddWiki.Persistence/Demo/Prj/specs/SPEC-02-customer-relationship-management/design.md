---
title: "SPEC-02 Customer relationship management: design"
summary: Draft architecture, data model and API of the sales CRM - written while the requirements wait for approval.
tags: [spec, crm, design]
---

Draft. The requirements in [requirements.md](requirements.md) are waiting for approval; this design follows them and
will be reviewed once they are approved. Work items are in [tasks.md](tasks.md).

## Architecture

- One .NET 11 service `crm-api` with a PostgreSQL database `crm`; a React front end for the sales team behind single sign-on.
- Reports read from the same database through SQL views; the data volume (tens of thousands of deals) does not justify a warehouse.
- Reminders (R4.2) and overdue marks (R3.3) come from a worker that runs every morning at 06:00 local time.
- Every change to a deal writes a row to `deal_history`, which feeds the pipeline history (R5.2) and stage durations (R5.3).

## Data model

| Table | Key columns | Notes |
|---|---|---|
| `companies` | `id`, `name`, `country`, `tax_number`, `owner_id` | unique `tax_number` where not null (R1.2) |
| `contacts` | `id`, `company_id`, `name`, `email`, `phone`, `opted_out_at` | `check (email is not null or phone is not null)` (R2.1) |
| `deal_stages` | `id`, `name`, `position`, `max_days` | `max_days` is the limit for R5.3 |
| `deals` | `id`, `company_id`, `owner_id`, `stage_id`, `value`, `currency`, `expected_close`, `closed_at`, `loss_reason` | |
| `deal_history` | `deal_id`, `field`, `old_value`, `new_value`, `changed_by`, `changed_at` | append-only |
| `activities` | `id`, `type`, `at`, `notes`, `contact_id`, `deal_id`, `follow_up_on` | |
| `targets` | `user_id`, `month`, `amount`, `currency` | for R6.1 |

Values are stored with their currency; reports convert with the monthly rate table from the ERP.

## API

| Method and path | Requirement |
|---|---|
| `POST /api/companies`, `POST /api/companies/{id}/merge` | R1 |
| `POST /api/companies/{id}/contacts`, `POST /api/contacts/{id}/opt-out` | R2 |
| `POST /api/deals`, `POST /api/deals/{id}/stage`, `POST /api/deals/{id}/close` | R3, R5.2 |
| `POST /api/activities` | R4 |
| `GET /api/pipeline` | R5.1, R5.3 |
| `GET /api/reports/won-by-owner?month=`, `GET /api/reports/conversion`, with `Accept: text/csv` for export | R6 |

## Decisions

- **Merge instead of delete.** Duplicates are merged (R1.3) so history is never lost; the removed record keeps a pointer to the kept one for old links.
- **CSV export reuses the report query** (R6.3), so the file can never disagree with the screen.
- **Stage limits live in data, not code** (`deal_stages.max_days`), so sales managers can tune them.

## Open questions

- Which currency the targets are set in when a salesperson sells in several.
- Whether partners (resellers) get read-only access in a later phase.
