# Audit log

Who did what, to what, from where, and whether it went through. Admins and the owner read it on the
**Audit log** screen (`GET /api/audit`) and export it as CSV (`GET /api/audit/export`).

## How an entry is written

- Handlers call `AuditLog.Record(...)` (`src/SddWiki.Api/Features/Audit/AuditLog.cs`). It only adds the entry to the
  `DbContext`, so the command's transaction saves it **with the change**: a command that fails is rolled back and leaves
  no entry (a stale page save, a refused phase move).
- A refused sign-in is the exception on purpose: `SignIn` returns its refusal as a successful outcome, so the
  `SignInFailed` entry is saved. A login that does not exist is recorded with the typed login and no user.
- Downloads are reads outside a command; they use `RecordNowAsync`, which saves at once.
- The address comes from the request; `Via` is `Mcp` when an agent acted through `/mcp` in the token owner's name.
- Nothing secret goes into the text: no passwords, no tokens (only the token's name and hint), no OIDC client secret
  (only "new client secret").

## What is recorded

| Kind | When |
| --- | --- |
| `SignIn`, `SignInFailed`, `AccountLocked` | password and provider sign-ins, refusals with the reason, the lock after too many wrong passwords |
| `Account` | account created, changed, disabled, enabled, unlocked, password reset or changed, provider link decided, access token created or revoked |
| `Permission` | instance role, ownership handed over, space membership and role, space visibility |
| `Space` | space created, renamed, archived, restored, deleted |
| `Edit`, `Upload`, `Download` | page created, saved (`v3 → v4: note`), moved, deleted, restored; folders; uploads with counts; page, folder, spec and audit-log downloads |
| `Spec` | spec created or deleted, phase moved, owner changed, approval asked for and decided |
| `Settings` | sign-in provider settings |
| `Backup`, `Restore` | every backup (scheduled ones "via System") and every restore of a space, failed ones as Refused with the reason; see [backups](backups.md) |

The screen groups kinds into **Security**, **Content** and **Backups** (`AuditGroup`).

## Storage and rules

- Table `wiki.audit_entries`, indexed by time, by kind and time, by person and time.
- The application never changes or deletes an entry. A deleted account leaves its entries with the id and no name.
- The CSV starts with a UTF-8 BOM (Polish letters in a spreadsheet) and prefixes cells that start like a formula
  (`=`, `+`, `-`, `@`) with an apostrophe, so a typed login cannot run as a formula. At most 50 000 rows per export;
  the export is itself recorded.
- Retention (how long entries are kept) is a separate job, not built yet.

Tests: `tests/SddWiki.Api.Tests/AuditTests.cs`.
