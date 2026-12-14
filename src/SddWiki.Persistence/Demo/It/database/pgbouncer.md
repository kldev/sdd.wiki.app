---
title: PgBouncer
summary: Why services connect to PostgreSQL through PgBouncer, how the pool modes differ, our configuration and what transaction pooling forbids.
tags: [database, postgresql, pgbouncer, performance]
---

PgBouncer is a connection pooler that sits between the services and [PostgreSQL](postgresql.md). Services connect to
PgBouncer as if it were the database; PgBouncer keeps a small number of real server connections and lends them out.

## Why we need it

- A PostgreSQL connection is a server process with its own memory; a few hundred are fine, a few thousand are not.
- Each pod keeps its own client-side pool. 40 pods × 20 connections = 800 connections, most of them idle.
- With PgBouncer, those 800 client connections share, for example, 40 server connections - enough, because a connection is busy only while a transaction runs.

## Pool modes

| Mode | A server connection is returned when… | Use it for |
|---|---|---|
| `session` (default) | the client disconnects | tools that need session state: migrations, `LISTEN`, admin work |
| `transaction` | the transaction ends | application traffic - our default |
| `statement` | each statement ends | almost never: multi-statement transactions are refused |

## Our configuration

```ini
[databases]
; the application pool: transaction mode
orders = host=pg-orders.db.svc port=5432 dbname=orders pool_mode=transaction
; migrations and tools: session mode, smaller pool
orders_admin = host=pg-orders.db.svc port=5432 dbname=orders pool_mode=session pool_size=5

[pgbouncer]
listen_addr = 0.0.0.0
listen_port = 6432
auth_type = scram-sha-256
auth_file = /etc/pgbouncer/userlist.txt

max_client_conn = 2000
default_pool_size = 40
min_pool_size = 5
reserve_pool_size = 5
reserve_pool_timeout = 3

; protocol-level prepared statements in transaction mode (default 200 since PgBouncer 1.24)
max_prepared_statements = 200

server_idle_timeout = 300
query_wait_timeout = 30
```

- `default_pool_size` (20 by default) is the number of server connections per user and database pair. Size it from the database: the sum over all pools must stay below `max_connections` minus a margin for admins and replication.
- `max_client_conn` (100 by default) limits client connections; raise the file descriptor limit with it.
- `query_wait_timeout` turns "the pool is exhausted" into a clear error after 30 s instead of a hang.

## What transaction pooling forbids

Each transaction may run on a different server connection, so nothing may outlive a transaction:

| Does not work | Use instead |
|---|---|
| `SET search_path = …` or `SET app.tenant_id = …` | `SET LOCAL …` or `set_config('app.tenant_id', '…', true)` inside the transaction |
| `LISTEN` / `NOTIFY` subscriptions | a direct connection or the session-mode pool |
| Session advisory locks (`pg_advisory_lock`) | transaction advisory locks (`pg_advisory_xact_lock`) |
| Temporary tables used across transactions | create and use them in one transaction (`on commit drop`) |
| Cursors `WITH HOLD` | keyset pagination |

Our [row-level security](row-level-security.md) setup follows this rule: the tenant is set with `set_config(…, true)`
at the start of every transaction.

## .NET (Npgsql) behind PgBouncer

```text
Host=pgbouncer.db.svc;Port=6432;Database=orders;Username=orders_app;Password=…;
Maximum Pool Size=20;No Reset On Close=true
```

- `No Reset On Close=true` - Npgsql normally resets the session when a pooled connection is returned. In transaction mode that reset is pointless (the next transaction gets another server connection anyway) and costs a round trip.
- Npgsql prepares frequently used statements automatically when `Max Auto Prepare` is set; it works in transaction mode thanks to `max_prepared_statements` in PgBouncer.
- Keep the client pool small (`Maximum Pool Size`): PgBouncer is the real pool; the client pool only saves the TCP handshake.

## Checking the pool

Connect to the virtual `pgbouncer` database with an admin user:

```sql
show pools;    -- cl_waiting > 0 for long means the pool is too small or transactions are too long
show stats;    -- queries and transactions per second, average wait
show clients;
```

Long transactions are the usual reason for waiting clients - look for `idle in transaction` sessions in
`pg_stat_activity` before you raise the pool size.
