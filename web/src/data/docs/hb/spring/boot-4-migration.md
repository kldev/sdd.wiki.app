---
title: Spring Boot 4 migration notes
author: 3
updated: 2026-12-11T17:45
version: 7
tags: spring, kotlin, java
summary: What broke for us when moving from Boot 3 - check against the official guide.
---
## Our checklist

1. Move to Java 25 toolchain.
2. Replace starters that were split into modules.
3. Jackson 3 changed packages - search for `com.fasterxml` imports.
4. Run the full test suite against the real database image.

> These are notes from our projects, not the official guide. Read the release notes first.
