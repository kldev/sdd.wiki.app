# Backups

Admins and the owner back the wiki up to any S3 compatible storage (AWS S3, MinIO, RustFS, Cloudflare R2), every
night and on demand, and bring one space back from a backup. Screen: **Administration → Backups**. Code:
`src/SddWiki.Domain/Backups/` (rules) and `src/SddWiki.Api/Features/Backups/` (archive, S3, worker, endpoints).

## What a backup holds

One `.tar.gz` per backup, at `s3://<bucket>/<prefix><UTC time>Z-<8 characters of its id>.tar.gz`. It opens with
plain `tar xzf`:

| File | Content |
|---|---|
| `data.json` | spaces with members (by login and role), folders and pages with **every version**; users without passwords, sessions or tokens |
| `spaces/<key>/<path>.md` | the current text of every page, readable without the app |
| `spaces/<key>/specs/SPEC-NN/{requirements,design,tasks}.md` | each spec as its Markdown export |
| `manifest.json` | last: schema version, time and the SHA-256 and size of every file above |

Specs are in the archive only as Markdown for reading; a restore does not bring them back.

## Running

```mermaid
flowchart LR
    Screen["Run backup now"] -->|POST /api/backups| Row["backups row, status Running"]
    Timer["every minute: due?"] --> Row
    Row --> Worker["BackupWorker - one job at a time"]
    Worker --> Archive["tar.gz in a temp file"] --> S3[(S3 bucket)]
    Worker --> Done["Succeeded / Failed + audit entry"] --> Retention["expired backups removed"]
```

- **One at a time.** A partial unique index (`ix_backups_single_running`) allows one `Running` row; a second start
  answers 409 `backup.running`. Rows left `Running` by a stopped app are marked failed at the next start.
- **Nightly.** When the schedule is on, the worker checks every minute whether the local time in the chosen time zone
  is past `dailyAt` and no scheduled backup ran that local day (`BackupPolicy.IsDue`).
- **Retention** after each successful backup (`BackupPolicy.Expired`): daily and manual backups and failed rows after
  `keepDaily` days; the first scheduled backup of a month (`monthly`) after `keepMonthly` months; safety backups
  before a restore after 90 days. The newest successful backup is never removed. A delete that fails is tried again
  after the next backup.
- **Audit.** Every backup writes a `Backup` entry (scheduled ones via `System`), a failure as `Refused` with the
  reason; downloading an archive writes a `Download` entry.

## Settings and the secret

`PUT /api/backups/settings` stores endpoint, bucket, region, prefix, access key id, path-style and the schedule. The
secret access key is encrypted with the app's Data Protection keys (`BackupSecretProtector`; the keys are in
`wiki.data_protection_keys`, so a dump of the database takes them along) and never sent back: the screen sees only
when it was saved, and an empty secret keeps the saved one. If the keys are lost (the table emptied, a database
restored without it), the saved secret can no longer be read - backups then fail with "save it again".

**Test saved target** (`POST /api/backups/settings/test`) finds the bucket (creating it when missing), writes a test
object, reads it back and deletes it, and says which step failed.

Development defaults (`Backups:Defaults`) only prefill the form while nothing is saved; docker compose points them at
its `s3` service (RustFS).

## Restoring a space

`POST /api/backups/{id}/restore` with the space key and the same key typed again as confirmation. In the background:

1. A **safety backup** (`BeforeRestore`) of the current state. If it fails, nothing is restored.
2. The source archive is downloaded and its `data.json` read.
3. In **one transaction**, through the domain:
   - pages are matched by id: a different text becomes a **new version** with origin `BackupRestore` and the note
     "Restored from the backup of …" - the history before it stays; a different path moves the page back;
   - pages deleted since come back at their path; pages created since are deleted (they stay in the safety backup);
   - name, description, visibility and archive state of the space go back; a space deleted since is created again;
   - members are set by login (admins first); members added since are removed; logins without an account are
     skipped and counted.
4. The run records its summary (`3 page(s) restored, 1 recreated, …`) and a `Restore` audit entry.

Accounts, passwords, sessions, other spaces and specs are not touched. Restoring the whole wiki and encrypting the
archive before upload are not built yet.

## Tests

- `tests/SddWiki.Domain.Tests/Backups/BackupPolicyTests.cs` - due time, settings validation, retention, restore rules.
- `tests/SddWiki.Api.Tests/BackupsTests.cs` - against a real RustFS container: settings without the secret in the
  answer, the connection test, a backup and its archive, a restore of a changed space, the safety backup and the
  audit entries; a wrong secret fails the test and the backup with a reason.
