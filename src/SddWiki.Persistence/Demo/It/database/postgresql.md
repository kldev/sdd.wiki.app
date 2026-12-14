---
title: PostgreSQL
summary: How we use PostgreSQL - versions, schema conventions, types, indexes, reading query plans, timeouts and safe migrations.
tags: [database, postgresql]
---

PostgreSQL is our default database. Every service owns its database (or at least its schema) and nobody else reads its
tables directly - other services use its API. This page covers the conventions; connection pooling is on
[PgBouncer](pgbouncer.md), tenant isolation on [row-level security](row-level-security.md) and query patterns on
[SQL joins](sql-joins.md).

## Versions

- New services start on the newest major version our platform offers (PostgreSQL 18 today).
- A major version is supported for five years; we upgrade before the last year starts.
- The client library follows the server: Npgsql for .NET, the official JDBC driver for Java, `pg` for Node.js.

## Schema conventions

| Thing | Convention | Example |
|---|---|---|
| Schema | one per service | `orders` |
| Tables | plural, snake_case | `order_lines` |
| Columns | snake_case | `created_at` |
| Primary key | `id` | `id uuid primary key` |
| Foreign key | `<table singular>_id` | `customer_id` |
| Indexes | `ix_<table>_<columns>` | `ix_orders_customer_id` |
| Unique constraints | `ux_<table>_<columns>` | `ux_customers_email` |

## Types we use

| Data | Type | Why |
|---|---|---|
| Identifiers | `uuid` (version 7 from the app or `uuidv7()`) | time-ordered, so indexes stay compact |
| Points in time | `timestamptz` | stored in UTC, never ambiguous |
| Dates without time | `date` | birthdays, due dates |
| Money | `numeric(19,4)` | exact; never `float` or `real` |
| Text | `text` with a `check` on length if needed | `varchar(n)` gives no speed advantage |
| Flexible attributes | `jsonb` | only for data you do not filter on often |

```sql
create table orders.orders (
    id           uuid primary key,
    customer_id  uuid not null references orders.customers (id),
    status       text not null check (status in ('new', 'paid', 'shipped', 'cancelled')),
    total        numeric(19,4) not null check (total >= 0),
    created_at   timestamptz not null default now()
);

create index ix_orders_customer_id on orders.orders (customer_id);
```

## Indexes

- Index every foreign key you join or delete by - PostgreSQL does not do it for you.
- A partial index for the rows you actually query: `create index ix_orders_open on orders.orders (created_at) where status in ('new', 'paid');`.
- `GIN` indexes for `jsonb` containment (`@>`) and full-text search (`tsvector`).
- On a live table, always `create index concurrently` - a plain `create index` blocks writes until it finishes.
- Unused indexes cost every insert and update; check `pg_stat_user_indexes.idx_scan` once a quarter.

## Reading a query plan

```sql
explain (analyze, buffers)
select o.id, o.total
from orders.orders o
where o.customer_id = '0193a1c2-5f4e-7b3a-9c1d-2e8f7a6b5c4d'
  and o.status = 'paid';
```

What to look for:

- `Seq Scan` on a large table where you expected an index - a missing or unusable index.
- Estimated rows far from actual rows - statistics are stale (`analyze orders.orders;`) or the condition is too complex for the planner.
- `Buffers: shared read` much higher than `shared hit` - the data is not in memory; the query reads from disk.
- A `Nested Loop` over many thousands of rows - often a join without a usable index.

## Timeouts

Set them per role so a runaway query cannot hold locks for hours:

```sql
alter role orders_app set statement_timeout = '30s';
alter role orders_app set idle_in_transaction_session_timeout = '60s';
alter role orders_app set lock_timeout = '5s';
```

## Migrations without downtime

- Migrations run from a separate step before the new version starts (in our charts: a Job or an init step), never from every pod at start-up.
- Adding a nullable column or a column with a constant default is instant.
- Adding `not null` to an existing column: add a `check (col is not null) not valid` constraint, `validate constraint` it, then set `not null`.
- Renaming or dropping a column takes two releases: first stop using it, then remove it.
- Set `lock_timeout` in the migration session, so a migration that waits for a lock fails fast instead of blocking every query behind it.

## Connections

Every PostgreSQL connection is a separate server process with its own memory. Hundreds of pods with a pool of 20 each
would exhaust `max_connections` long before the CPU is busy - that is why the services connect through
[PgBouncer](pgbouncer.md).
