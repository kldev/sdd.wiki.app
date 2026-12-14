---
title: SQL joins with examples
summary: Inner, left, right and full outer joins on one small example, anti-joins, the ON versus WHERE trap, counting with outer joins, NOT IN with NULL and LATERAL.
tags: [database, sql, postgresql, examples]
---

All examples run on [PostgreSQL](postgresql.md) and use the same two small tables, so you can paste them into `psql`
and compare the results.

## The example data

```sql
create table customers (id int primary key, name text not null);
create table orders (id int primary key, customer_id int references customers (id), total numeric not null);

insert into customers values (1, 'Alder'), (2, 'Birch'), (3, 'Cedar');
insert into orders values (10, 1, 120), (11, 1, 80), (12, 2, 50), (13, null, 30);
```

Cedar has no orders; order 13 has no customer (a guest checkout).

## Inner join: only matching rows

```sql
select c.name, o.id as order_id, o.total
from customers c
join orders o on o.customer_id = c.id
order by o.id;
```

| name | order_id | total |
|---|---|---|
| Alder | 10 | 120 |
| Alder | 11 | 80 |
| Birch | 12 | 50 |

Cedar (no orders) and order 13 (no customer) are gone.

## Left outer join: every row from the left

```sql
select c.name, o.id as order_id, o.total
from customers c
left join orders o on o.customer_id = c.id
order by c.id, o.id;
```

| name | order_id | total |
|---|---|---|
| Alder | 10 | 120 |
| Alder | 11 | 80 |
| Birch | 12 | 50 |
| Cedar | null | null |

Cedar stays, with `null` in the columns of `orders`.

## Right outer join

`a right join b` is the same as `b left join a`. We always write the left form - one direction is easier to read:

```sql
-- every order, with the customer if there is one
select o.id as order_id, c.name
from orders o
left join customers c on c.id = o.customer_id
order by o.id;
```

| order_id | name |
|---|---|
| 10 | Alder |
| 11 | Alder |
| 12 | Birch |
| 13 | null |

## Full outer join: everything from both sides

Useful for reconciliation - comparing two lists and seeing what is missing on either side.

```sql
select c.name, o.id as order_id
from customers c
full join orders o on o.customer_id = c.id
order by c.id nulls last, o.id;
```

| name | order_id |
|---|---|
| Alder | 10 |
| Alder | 11 |
| Birch | 12 |
| Cedar | null |
| null | 13 |

## Anti-join: rows without a match

Customers who never ordered. Two correct forms:

```sql
-- NOT EXISTS: says what it means, handles nulls correctly
select c.name
from customers c
where not exists (select 1 from orders o where o.customer_id = c.id);

-- LEFT JOIN ... IS NULL: the same result
select c.name
from customers c
left join orders o on o.customer_id = c.id
where o.id is null;
```

Both return Cedar. PostgreSQL plans them the same way; we prefer `not exists` for readability.

## The NOT IN trap

```sql
-- customers whose id is not among the orders' customer ids
select c.name
from customers c
where c.id not in (select o.customer_id from orders o);
```

This returns no rows at all, not Cedar. Order 13 has `customer_id = null`, and `3 not in (1, 1, 2, null)` is not
true but unknown - so every row is filtered out. Use `not exists` instead, or exclude nulls in the subquery.

## ON or WHERE: the condition that turns a left join into an inner join

"All customers, with their orders above 60":

```sql
-- wrong: the WHERE removes the rows where o.total is null - Birch and Cedar disappear
select c.name, o.id as order_id
from customers c
left join orders o on o.customer_id = c.id
where o.total > 60;

-- right: the condition belongs to the join, every customer stays
select c.name, o.id as order_id
from customers c
left join orders o on o.customer_id = c.id and o.total > 60
order by c.id, o.id;
```

| name | order_id |
|---|---|
| Alder | 10 |
| Alder | 11 |
| Birch | null |
| Cedar | null |

Rule: conditions on the outer table of a left join go into `on`; conditions in `where` apply after the join and drop
the `null` rows.

## Counting with an outer join

```sql
select c.name, count(o.id) as orders, coalesce(sum(o.total), 0) as revenue
from customers c
left join orders o on o.customer_id = c.id
group by c.id, c.name
order by c.id;
```

| name | orders | revenue |
|---|---|---|
| Alder | 2 | 200 |
| Birch | 1 | 50 |
| Cedar | 0 | 0 |

- `count(o.id)` counts only matched orders; `count(*)` would give Cedar 1, because the joined row exists.
- `sum` over no rows is `null`, hence `coalesce`.

## Top N per group: LATERAL

"Each customer with their largest order":

```sql
select c.name, top.id as order_id, top.total
from customers c
left join lateral (
    select o.id, o.total
    from orders o
    where o.customer_id = c.id
    order by o.total desc
    limit 1
) top on true
order by c.id;
```

| name | order_id | total |
|---|---|---|
| Alder | 10 | 120 |
| Birch | 12 | 50 |
| Cedar | null | null |

`lateral` lets the subquery use columns of the row on its left; `left join … on true` keeps customers without orders.
With an index on `orders (customer_id, total desc)` this is one short index scan per customer.

## Joins and tenants

In multi-tenant tables, join on the tenant as well (`on o.customer_id = c.id and o.tenant_id = c.tenant_id`) - it
lets the planner use the composite indexes, and with [row-level security](row-level-security.md) both sides are
filtered to the current tenant anyway.
