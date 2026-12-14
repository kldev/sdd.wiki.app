# Development

How to run SDD Wiki on your machine while working on it: PostgreSQL in Docker, the Migrator and the Api with
`dotnet run`, the React front with Vite. To run the finished app in containers instead, see
[README - Run it (Docker)](README.md#run-it-docker).

## Prerequisites

| Tool | Version | Why |
|---|---|---|
| .NET SDK | 11.0.101 or a later feature band (`global.json`) | Api, Migrator, tests |
| Docker with Compose | Docker Desktop or Engine | PostgreSQL, Keycloak, Testcontainers in the API tests |
| Node.js | 24 (the version the `Dockerfile` builds with) | the front |
| Yarn | 4.19 through corepack (`packageManager` in `web/package.json`) | the front |

Once after cloning:

```bash
dotnet tool restore              # dotnet-ef and csharpier from dotnet-tools.json
cd web && corepack enable && yarn install
```

`.env` is optional for development. Copy `.env-sample` to `.env` only to change the ports or the database password;
if you change `POSTGRES_USER`, `POSTGRES_PASSWORD` or `DB_PORT`, change the connection string in
`src/SddWiki.Api/appsettings.Development.json` and `src/SddWiki.Migrator/appsettings.Development.json` too.

## Run it

The quickest way is the menu script: it asks what to do (everything in Docker, Api, front, migrations, seeds, status,
stop, start over, tests). An action can also be given directly, e.g. `./manage.sh seed-demo`; `help` lists them.
The files in the repository root only call `scripts/manage.sh` and `scripts/manage.ps1`.

- **Docker only, no .NET SDK:** "Start everything in Docker" builds and starts the app, then asks whether to add the
  demo content. Migrations and seeds run with `dotnet run` when the SDK is there, otherwise in the `migrate`
  container, as Development for that one run (the app stays Production). `MIGRATOR_IN_DOCKER=1` uses the container
  even with the SDK installed.
- "Start over" deletes the data, creates the database again and asks about the demo content too.

```bash
./manage.sh                      # Linux, macOS, Git Bash
.\manage.ps1                     # Windows PowerShell
```

Or step by step.

Terminal 1 - database, migrations, Api:

```bash
scripts/dev.sh                   # Linux, macOS, Git Bash
.\scripts\dev.ps1                # Windows PowerShell
```

The script does three steps, which you can also run by hand:

```bash
docker compose up -d --wait db                # PostgreSQL 18 on 127.0.0.1:5433
dotnet run --project src/SddWiki.Migrator     # applies the EF Core migrations, creates the owner, exits
dotnet run --project src/SddWiki.Api          # API on http://localhost:5180
```

Terminal 2 - front:

```bash
cd web
yarn dev                         # http://localhost:5173
```

Open **http://localhost:5173**. Vite passes `/api`, `/health` and `/openapi` to the Api on port 5180, so there is no
CORS to set up. The Api alone answers on http://localhost:5180 (it serves the SPA from `wwwroot` only after
`yarn build`).

| Address | What |
|---|---|
| http://localhost:5173 | front (Vite, hot reload) |
| http://localhost:5180 | Api |
| http://localhost:5180/openapi/v1.json | OpenAPI document |
| http://localhost:5180/health/ready | 200 when the database is migrated, 503 before the Migrator has run |
| 127.0.0.1:5433 | PostgreSQL, database `sddwiki`, user `infra`, password `infra` |
| 127.0.0.1:9100 | S3 for backups (RustFS, service `s3`), key `sddwiki`, secret `sddwiki-dev-secret`; console on :9101 |

## First sign-in

On an empty database the Migrator creates the owner: **login `owner`, password `wiki123`**, active at once - no
password change at the first sign-in. The same defaults come from `appsettings.Development.json` (`dotnet run`) and
from `docker-compose.yml` (Docker), so no `.env` is needed.

To change them, copy `.env-sample` to `.env`: `OWNER_LOGIN`, `OWNER_FULL_NAME`, `OWNER_EMAIL`, `OWNER_PASSWORD` and
`OWNER_MUST_CHANGE_PASSWORD` (`true` = the owner sets an own password at the first sign-in). Docker compose reads the
file, and so does `dotnet run` of the Migrator in Development (it prints `Owner settings from …/.env`). Environment
variables (`Owner__Password=…`) win over both.

These defaults are for development only; a production installation gets its own compose file with an own owner
password and the change at the first sign-in.

Lost it? Get a new temporary password:

```bash
dotnet run --project src/SddWiki.Migrator -- --reset-owner-password
```

The shortest password people may choose is `Passwords:MinLength` (6 by default; `PASSWORD_MIN_LENGTH` in Docker).

## Development accounts (seed)

Ready-made accounts besides the owner, all with the password **`wiki123`** (stored as a bcrypt hash, work factor 12):

```bash
dotnet run --project src/SddWiki.Migrator -- --seed
```

| Login | Role | Name |
|---|---|---|
| `pnair` | Admin | Priya Nair |
| `tsilva` | Member | Tomás Silva |
| `lfischer` | Member | Lena Fischer |
| `sokafor` | Member | Sam Okafor |

- The accounts are active and do not ask for a new password at the first sign-in.
- The owner is never seeded: the Migrator creates it first from the settings (see First sign-in), then `--seed` adds these
  four. The order of runs does not matter - a plain run and a later `--seed` end up the same as `--seed` at once.
- A login that already exists is left as it is, so `--seed` can run again.
- It works only in the Development environment (`dotnet run` sets it through `launchSettings.json`); the Docker
  image refuses it, so a known password never reaches a real installation.
- The people are fictional (the same as in the design data); `acme-dev.example` is a reserved example domain.

## Demo content (seed-demo)

A wiki to click through instead of an empty instance: two spaces, both visible to everyone.

- **IT** ("IT department"): twenty-one pages of an internal IT department wiki, one of them a test page of everything the wiki draws (`wiki-features.md`).
- **PRJ** ("Projects"): an overview page and three fully written specs for the Specs (SDD) screen, each in another
  phase.

```bash
dotnet run --project src/SddWiki.Migrator -- --seed-demo
./manage.sh seed-demo            # the same; without the .NET SDK it runs in the migrate container
```

- It adds the development accounts first (as `--seed` does), then the spaces, pages and specs. It needs the instance
  owner, which the Migrator's owner step creates on an empty database.
- Space roles: `pnair` Admin, `tsilva` and `lfischer` Editors, `sokafor` Reader. In PRJ the owner is an Editor too:
  the person who signs off the specs.
- IT pages: C# conventions, .NET 10 and 11, Kubernetes basics, Helm charts, requests and limits, pod examples for
  .NET, Java, Node.js and a queue worker, PostgreSQL, PgBouncer, row-level security, SQL joins with examples, a
  React + TanStack Start (SSR) starter and the architecture of an application group (careers site and ATS as two
  projects, events through an outbox and RabbitMQ, one PostgreSQL server with a database per application) with Mermaid
  diagrams. They link to each other, have front matter (title, summary, tags) and are
  found by search.
- PRJ specs (records in the space, not pages - edited on the Specs screen, exported as Markdown):

  | Spec | Phase | What it shows |
  |---|---|---|
  | SPEC-01 Applicant tracking system | Design | requirements rejected once with a comment, then approved |
  | SPEC-02 Customer relationship management | Requirements | an approval asked of the owner, still pending: sign in as `owner` to decide it |
  | SPEC-03 Mobile task app | Implementation | an approved requirement (R3) changed afterwards: version 2, tasks T4 and T5 marked for review, some tasks done |

  Requirements, design, tasks, phases and approvals go through the same rules as the spec screen, marked "seed" in
  the spec history; the dates are spread over the last two months.
- It can run again: a space, a page or a spec with the same title in PRJ is left as it is, so your edits stay. A demo
  page or spec you deleted comes back on the next run.
- Development only, like `--seed`: outside Development it exits with code 3 and adds nothing.
- The pages are Markdown files in `src/SddWiki.Persistence/Demo/It/` and `Demo/Prj/`, embedded in the assembly; the
  lists of pages and authors are in `ItWiki.cs`. The spec text is in `ProjectSpecData.cs`, their designs in
  `Demo/Prj/designs/`, the phases and approvals in `ProjectSpecs.cs`.

## Agents through MCP (Claude Code, Claude Desktop)

The API serves an MCP server at `/mcp` (streamable HTTP, no sessions). An agent signs in with a personal access token and acts
with exactly the rights of the person who made it.

1. In the wiki open **My account → Access tokens for agents → New token**, give it a name and how long it lasts. The token
   (`sddw_…`) is shown once; the wiki keeps only its hash and its first characters.
2. Add the server to Claude Code (the dialog shows this command with the token filled in):

   ```bash
   claude mcp add --transport http sdd-wiki http://localhost:5180/mcp --header "Authorization: Bearer sddw_..."
   ```

   With `yarn dev` the dialog shows `http://localhost:5173/mcp`, which Vite forwards to the API; both addresses work.

What the agent can do:

| Tools | |
|---|---|
| `list_spaces`, `list_specs`, `get_spec`, `export_spec` | read specs (requirements with criteria R3.2, design, tasks T5, history) |
| `create_spec`, `add_requirement`, `update_requirement`, `remove_requirement` | write requirements; criteria in EARS style |
| `add_task`, `update_task`, `set_task_status`, `save_design` | write tasks and the design |
| `search_pages`, `list_pages`, `read_page` | read wiki pages (no writing) |

- Every change sends the spec's `revision`; an old one is refused with `spec.stale`, the agent reads the spec again and repeats.
- Changes show in the spec's History as "via MCP".
- Phases, approvals and deleting a spec are not tools: they stay with people on the screen.
- A token opens only `/mcp`, not the REST API; it stops working at once when revoked, when it expires or when its account
  is blocked.

## Everyday tasks

| Task | Command |
|---|---|
| tests (domain + API on PostgreSQL in Testcontainers, needs Docker) | `dotnet test` |
| formatting C# | `dotnet csharpier format .` |
| lint the front | `cd web && yarn lint` |
| end-to-end tests of the front, screenshots to `docs/screens` (needs Docker and Chrome) | `cd web && yarn e2e:all` |
| new migration | `dotnet ef migrations add <Name> --project src/SddWiki.Persistence --output-dir Migrations`, then run the Migrator |
| regenerate the API client after an API change (Api running) | `cd web && API_URL=http://localhost:5180 yarn api:gen` (PowerShell: `$env:API_URL='http://localhost:5180'; yarn api:gen`) |
| build the front into the Api's `wwwroot` | `cd web && yarn build` |

`web/src/api/endpoints` and `web/src/api/models` are generated by orval - never edit them by hand.

## End-to-end tests and screenshots

`web/e2e/screens.spec.ts` (Playwright, the installed Chrome) clicks through the real app - sign-in, documents, specs,
administration, backups, audit, a Reader's view, a narrow screen - and saves numbered screenshots to `docs/screens/`
with an index page [docs/screens.md](docs/screens.md).

```bash
cd web
yarn e2e:all                     # = yarn e2e:stack && yarn e2e
yarn e2e:stack                   # a clean app with the demo content: compose project sddwiki-e2e on :8090
yarn e2e                         # only the tests, against the running e2e stack
yarn e2e:down                    # remove the e2e stack and its data
```

- The e2e stack has its own database and S3 (ports 8090, 5434, 9110, 9111), built from the working tree; the
  development stack on :8080 and its data stay untouched.
- The tests run in order and change the data (a new account, page versions, a backup), so run them on a fresh stack:
  `yarn e2e:all`. `E2E_BASE_URL` points them at another address.
- A failed test leaves a trace: `yarn playwright show-report`.

## Backups (S3)

```bash
docker compose up -d s3                         # RustFS on 127.0.0.1:9100, console on :9101
```

The Backups screen (Admin, Owner) starts prefilled with this target - in `dotnet run` from
`src/SddWiki.Api/appsettings.Development.json`, in Docker from the `Backups__Defaults__*` variables of the `app` service.
Save it once (an empty secret takes the development default), press **Test saved target** - the test creates the
bucket `sddwiki-backups` - and **Run backup now**. How it works: [docs/backups.md](docs/backups.md).

## Deploy to Kubernetes

`deploy/deploy.sh release` builds the image, pushes it to your registry and deploys the Helm chart to the production
cluster (settings in `deploy/prod.env`). Secrets and what the chart runs:
[deploy/README.md](deploy/README.md).

## External sign-in with Keycloak (optional)

```bash
docker compose --profile oidc up -d keycloak    # http://localhost:8081, realm "sddwiki"
```

Run the Api with `scripts/dev`, sign in as the owner and set on the Sign-in settings: authority
`http://localhost:8081/realms/sddwiki`, client `sddwiki`, the secret from `dev/keycloak/sddwiki-realm.json`
(local test values only). Development settings allow plain http (`Oidc:RequireHttpsMetadata` false). It works only
with the Api run by `dotnet run`: inside the app container `localhost` is the container itself.

## Start over

```bash
docker compose down -v           # removes the containers and the database volume
```

Then run `scripts/dev` again - the Migrator creates a fresh database and a new owner.

## Troubleshooting

- **Port 5433, 5180 or 5173 taken** - set `DB_PORT` in `.env` (and the connection strings), or stop what uses the port.
- **`/health/ready` answers 503 / API errors about missing tables** - the Migrator has not run after the last
  migration: `dotnet run --project src/SddWiki.Migrator`.
- **The front shows network errors** - the Api is not running on 5180; Vite only proxies to it.
- **`yarn` is an old 1.x** - run `corepack enable` in `web`.
