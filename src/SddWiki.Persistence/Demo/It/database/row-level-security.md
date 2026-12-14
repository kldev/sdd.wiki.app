---
title: Row-level security (RLS)
summary: Separating tenants inside one PostgreSQL database with row-level security - policies, the tenant setting per transaction, roles that bypass RLS and how to test it.
tags: [database, postgresql, security, rls]
---

Row-level security lets PostgreSQL itself filter the rows a query may see or change. We use it in multi-tenant
services as a second line of defence: the application already filters by tenant, and RLS makes sure a forgotten
`where tenant_id = …` returns nothing instead of another customer's data.

## The model

```sql
create table crm.contacts (
    id         uuid primary key,
    tenant_id  uuid not null,
    name       text not null,
    email      text
);
create index ix_contacts_tenant_id on crm.contacts (tenant_id);

alter table crm.contacts enable row level security;
alter table crm.contacts force row level security;

create policy tenant_isolation on crm.contacts
    using (tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid)
    with check (tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid);
```

- `enable row level security` switches RLS on. With no policy at all, nobody except the bypassing roles sees any row (default deny).
- `force row level security` applies the policies to the table owner too. Without it the owner - often the role the migrations run as - bypasses them.
- `using` filters the rows that `select`, `update` and `delete` can see.
- `with check` validates the rows that `insert` and `update` write: nobody can create a contact for another tenant.
- `current_setting('app.tenant_id', true)` returns `null` when the setting was never set (the `true` means "missing is fine"). But after a transaction that used `set_config(…, true)`, the same connection reports an empty string, and `''::uuid` is an error. `nullif(…, '')` turns both cases into `null`, so the comparison is never true and a query without a tenant sees nothing.

## Setting the tenant per transaction

The application sets the tenant at the start of every transaction, before any query:

```sql
begin;
select set_config('app.tenant_id', '0193a1c2-5f4e-7b3a-9c1d-2e8f7a6b5c4d', true);
select id, name from crm.contacts order by name;   -- only this tenant's contacts
commit;
```

The third argument `true` makes the setting local to the transaction. That is required behind
[PgBouncer](pgbouncer.md) in transaction mode: a session-level `set` would leak to whichever request gets the server
connection next.

In .NET we do it in one place: a `DbConnectionInterceptor` or a transaction behaviour that runs the `set_config` right
after `BeginTransaction`, taking the tenant from the authenticated user - never from a request parameter.

## Roles

| Role | RLS | Used by |
|---|---|---|
| `crm_owner` | owns the tables; `force` applies RLS to it as well | migrations |
| `crm_app` | normal role, policies apply | the service |
| `crm_support` | `bypassrls` | the reporting job that works across tenants, nothing else |

```sql
create role crm_app login;
grant usage on schema crm to crm_app;
grant select, insert, update, delete on all tables in schema crm to crm_app;

create role crm_support login bypassrls;
```

Superusers always bypass RLS - which is one more reason the service never connects as one.

## Several policies

Policies for the same command are combined with `or` (permissive, the default). A restrictive policy is combined with
`and` and narrows what the permissive ones allow:

```sql
-- support staff of the tenant may read, but only contacts that are not marked private
alter table crm.contacts add column is_private boolean not null default false;

create policy hide_private on crm.contacts
    as restrictive
    for select
    to crm_app
    using (not is_private or current_setting('app.can_see_private', true) = 'on');
```

## Views

A view normally runs with the rights of its owner, which may bypass the policies. Create views over RLS tables with
`security_invoker`, so the caller's policies apply:

```sql
create view crm.contact_list with (security_invoker = true) as
    select id, name from crm.contacts;
```

## Performance

- The policy condition is added to every query, so `tenant_id` must lead the indexes you query by: `(tenant_id, created_at)` rather than `(created_at)`.
- Keep policies simple. A policy with a subquery runs that subquery for every statement.
- Check the plan with `explain` under the application role - the filter from the policy shows up in it.

## Testing

Every multi-tenant service has an integration test against a real database that:

1. inserts rows for two tenants;
2. sets tenant A and checks that `select` returns only A's rows;
3. tries to `insert` a row with tenant B while A is set and expects an error (`new row violates row-level security policy`);
4. runs a query without setting the tenant and expects no rows - also on a connection that has just finished a transaction for another tenant, which is the normal state behind PgBouncer.

The join patterns used in tenant-aware reports are on [SQL joins](sql-joins.md).
