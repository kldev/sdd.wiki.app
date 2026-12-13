---
title: Liveness and readiness probes
author: 5
updated: 2026-11-30T09:15
version: 5
tags: kubernetes, operations
summary: Liveness restarts a stuck process, readiness takes a pod out of traffic.
---
## Two different questions

| Probe | Question | Failing means |
| --- | --- | --- |
| liveness | is the process stuck? | the pod is restarted |
| readiness | can it take traffic now? | the pod leaves the service |

Never check the database in liveness - a database outage would restart every pod.

~~~yaml
readinessProbe:
  httpGet: { path: /health/ready, port: 8080 }
  periodSeconds: 5
~~~
