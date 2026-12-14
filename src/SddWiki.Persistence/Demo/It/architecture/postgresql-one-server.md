---
title: One PostgreSQL server, separate databases
summary: Why the application group shares one PostgreSQL server but every application has its own database and roles, how they connect through PgBouncer, and how to move a database to its own server later without changing the applications.
tags: [architecture, postgresql, pgbouncer, operations]
---

All applications of a group run on one PostgreSQL server, `pg-main`. Each application has its own database on it. This
keeps one server to patch, back up and watch, while the applications stay as separate as if they had their own servers.
When one of them outgrows the shared server, its database moves out, and the applications do not notice.

## Today

```mermaid
flowchart TB
    careersApi["Careers API"] --> bouncer
    atsApi["ATS API"] --> bouncer
    atsWorker["ATS consumer"] --> bouncer
    bouncer["PgBouncer<br/>databases: careers, ats"]
    subgraph pgmain ["PostgreSQL 18 - pg-main"]
        careersDb[("careers<br/>owner careers_owner")]
        atsDb[("ats<br/>owner ats_owner")]
    end
    bouncer -- "careers" --> careersDb
    bouncer -- "ats" --> atsDb
```

- **A database per application**, never a schema per application in a shared database. A connection to PostgreSQL opens exactly one database, so the ATS cannot even write a query that joins the careers tables - the rule enforces itself.
- **Roles per application.** Roles belong to the whole server, so every name starts with the application: `careers_owner` owns the database and runs migrations, `careers_app` is what the API connects as. `PUBLIC` loses `CONNECT` on every database.
- **Every application connects to PgBouncer by the database name**, never to the server address. The address of the real server is written in one place: the [PgBouncer](../database/pgbouncer.md) configuration.
- **No `dblink` and no `postgres_fdw`** between application databases. They would bring back the coupling the separate databases took away, and they break when a database moves.

```sql
-- once per application, as a superuser
create role ats_owner login password '…';
create role ats_app login password '…';
create database ats owner ats_owner;
revoke all on database ats from public;
grant connect on database ats to ats_app;

-- then in database ats, as ats_owner (the migration tool does this)
alter default privileges in schema public grant select, insert, update, delete on tables to ats_app;
alter default privileges in schema public grant usage, select on sequences to ats_app;
```

```ini
; pgbouncer.ini
[databases]
careers = host=pg-main port=5432 dbname=careers
ats     = host=pg-main port=5432 dbname=ats
```

The ATS connection string is `Host=pgbouncer;Database=ats;Username=ats_app`, in every environment, and it stays that
way after a move.

## What the applications share, and when it starts to hurt

One server means one set of CPUs, memory, disk and WAL. Watch for the signs that an application should get its own:

| Sign | What it looks like |
|---|---|
| A noisy neighbour | One application's reports or batch jobs slow down the queries of the others |
| Different needs | One needs a large `work_mem` or a different PostgreSQL version, the others do not |
| Different recovery targets | The ATS must be restored to any minute, the careers site from last night is enough |
| Size | One database is most of the backup time and the disk |
| Access | Another team or a vendor must manage one database and must not see the rest |

## Later: moving a database to its own server

The plan for moving `ats` to a new server `pg-ats` with minutes of downtime, using logical replication:

```mermaid
flowchart LR
    subgraph before ["Before"]
        b1["PgBouncer: ats = pg-main"] --> m1[("pg-main<br/>careers, ats")]
    end
    subgraph during ["During"]
        m2[("pg-main<br/>publication ats_all")] -- "logical replication" --> n2[("pg-ats<br/>subscription")]
    end
    subgraph after ["After"]
        b3["PgBouncer: ats = pg-ats"] --> n3[("pg-ats<br/>ats")]
        b3 -. "careers stays" .-> m3[("pg-main<br/>careers")]
    end
    before --> during --> after
```

1. **Prepare the new server** with the same PostgreSQL major version or newer, the roles `ats_owner` and `ats_app`, and an empty database `ats`.
2. **Copy the schema**: `pg_dump --schema-only --dbname=ats` on pg-main, restore it on pg-ats.
3. **Start replication.** On pg-main in database ats: `create publication ats_all for all tables;` (needs `wal_level = logical`). On pg-ats: `create subscription ats_sub connection 'host=pg-main dbname=ats user=…' publication ats_all;` and wait until the initial copy is done and the lag is near zero.
4. **Switch.** Pause the `ats` database in PgBouncer (`PAUSE ats;`), wait for the lag to reach zero, set the sequences on pg-ats to the values from pg-main (logical replication does not copy sequence values), change the line in `pgbouncer.ini` to `host=pg-ats`, `RELOAD;` and `RESUME ats;`.
5. **Clean up** after a few quiet days: drop the subscription on pg-ats, the publication and the old `ats` database on pg-main.

For a small database a simpler way is fine: stop the ATS for a few minutes, `pg_dump -Fc` and `pg_restore` to the new
server, change PgBouncer, start the ATS. Either way the applications keep their connection strings, and the careers
site does not stop at all.

## Rules that keep the move possible

- The code never names the server, only the database through PgBouncer.
- Nothing joins, references or replicates across application databases.
- Migrations run per database with the owner role, not as a superuser.
- Backups and restores are tested per database (`pg_dump` of one database), not only for the whole server.
