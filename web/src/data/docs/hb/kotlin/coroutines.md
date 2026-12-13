---
title: Coroutines without surprises
author: 3
updated: 2026-11-07T10:20
version: 3
tags: kotlin
summary: Structured concurrency and the CancellationException rule.
---
## Rules

- Start coroutines in `coroutineScope`, never in `GlobalScope`.
- Rethrow `CancellationException` before catching `Exception`.

~~~kotlin
try {
    fetch()
} catch (e: CancellationException) {
    throw e
} catch (e: IOException) {
    log.warn("fetch failed", e)
}
~~~
