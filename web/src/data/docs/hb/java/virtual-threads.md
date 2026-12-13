---
title: Virtual threads
author: 3
updated: 2026-09-28T13:00
version: 2
tags: java
summary: Cheap threads for blocking I/O - and the pinning trap.
---
## When they help

Many requests waiting on I/O: HTTP calls, JDBC, file reads.

~~~java
try (var executor = Executors.newVirtualThreadPerTaskExecutor()) {
    executor.submit(() -> client.send(request, ofString()));
}
~~~

## When they do not

CPU-heavy work gains nothing. Check long `synchronized` blocks around I/O.
