---
title: Pod examples per runtime
summary: Copy-ready pod specs for .NET, Java, Node.js and queue workers, with the reasons behind each setting.
tags: [kubernetes, resources, examples]
---

Each page has a complete Deployment you can copy, a short "why" for every non-obvious line, and the same settings as
Helm values for our [chart layout](../helm-charts.md). The numbers are a starting point: tune them from metrics as
described on [requests and limits](../requests-and-limits.md).

| Runtime | Page | The one thing to get right |
|---|---|---|
| .NET (ASP.NET Core) | [.NET API](dotnet.md) | GC heap limit and processor count when there is no CPU limit |
| Java (JVM) | [Java](java.md) | heap as a percentage of the container limit, a startup probe |
| Node.js | [Node.js](nodejs.md) | `--max-old-space-size` below the limit, one process per pod, `SIGTERM` |
| Background worker | [Worker](worker.md) | no Service, a probe without HTTP, scaling on queue length |

## What every example has in common

```yaml
securityContext:              # pod level
  runAsNonRoot: true
  seccompProfile:
    type: RuntimeDefault
containers:
  - securityContext:          # container level
      allowPrivilegeEscalation: false
      readOnlyRootFilesystem: true
      capabilities:
        drop: [ALL]
```

- **Non-root, read-only root filesystem, no capabilities.** The cluster policy rejects pods without these. Anything that must write (temp files, caches) gets an `emptyDir` volume mounted at that path.
- **Memory request = memory limit, CPU request always, CPU limit only for workers** - our default policy.
- **Probes that answer different questions** - see [Kubernetes basics](../basics.md#probes).
- A graceful shutdown that fits inside `terminationGracePeriodSeconds` (30 s unless the page says otherwise).
