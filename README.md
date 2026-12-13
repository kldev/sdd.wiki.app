# SDD Wiki

Self-hosted, open-source wiki for specs and docs kept as Markdown files: spaces with members, versions of every
page, upload and download of `.md` files and folders, spec-driven development (requirements, design, tasks) and
nightly backups to S3. **Work in progress** - this is the skeleton.

## Run it (Docker)

```bash
scripts/install.sh        # Linux, macOS, Git Bash
.\scripts\install.ps1     # Windows PowerShell
```

Both do the same: build one image, start PostgreSQL, run the **Migrator** (applies the EF Core migrations and exits),
then start the app on http://localhost:8080. The app never migrates the database itself: until the Migrator has run,
`/health/ready` answers 503.

Settings: copy `.env-sample` to `.env` (database password, ports, the owner account).

**First sign-in.** On an empty database the Migrator creates the owner account (`OWNER_LOGIN`, `OWNER_FULL_NAME`,
`OWNER_EMAIL`). Its password is either `OWNER_PASSWORD` from `.env` (12+ characters) or, when that is empty, a
temporary one printed once by the Migrator and valid 72 hours. Either way the owner sets an own password at the first
sign-in; remove `OWNER_PASSWORD` from `.env` after the installation.

Lost the owner's password (or locked the account)? Get a new temporary one:

```bash
docker compose run --rm migrate --reset-owner-password
```

## Develop

```bash
scripts/dev.sh            # or .\scripts\dev.ps1 - database in Docker, Migrator, then the Api on http://localhost:5180
cd web && yarn dev        # front on http://localhost:5173, /api goes to the Api
dotnet test               # domain tests and API tests on PostgreSQL in Testcontainers (needs Docker)
dotnet csharpier format . # formatting, run by hand
```

New migration: `dotnet ef migrations add <Name> --project src/SddWiki.Persistence --output-dir Migrations`.

## Layout

| Path | What |
|---|---|
| `src/SddWiki.Domain` | domain model, plain C# |
| `src/SddWiki.Persistence` | EF Core for PostgreSQL: DbContext and migrations |
| `src/SddWiki.Api` | host: API (vertical slices), React SPA from `wwwroot`, health checks |
| `src/SddWiki.Migrator` | installation step: migrations |
| `web` | React front (Vite), `yarn build` writes into `src/SddWiki.Api/wwwroot` |
| `tests` | domain and API tests |
| `scripts` | install and dev scripts, each as `.sh` and `.ps1` |

Line endings are fixed in `.gitattributes`: LF everywhere, CRLF only for `.ps1`, `.cmd` and `.bat`.

## Stack

.NET 11, ASP.NET Core Minimal API, EF Core 11 with Npgsql, PostgreSQL 18, React 19, Vite, Tailwind CSS 4,
shadcn/ui, xUnit v3 with Testcontainers.
