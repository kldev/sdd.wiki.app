---
title: ADR 0003 - offline queue on the device
author: 4
updated: 2026-11-25T12:30
version: 2
tags: adr, mobile
summary: Deliveries confirmed without network are queued on the device and sent in order.
---
## Context

Couriers lose network in basements and lifts. A confirmed delivery must not be lost.

## Decision

Store confirmations in a local queue (Room) and send them in order when the network is back.
The server accepts each confirmation once (idempotency key).

## Consequences

The dispatcher may see a delivery a few minutes late.
