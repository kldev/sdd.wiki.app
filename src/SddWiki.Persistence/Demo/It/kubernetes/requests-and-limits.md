---
title: Requests and limits
summary: What CPU and memory requests and limits do, how throttling, OOMKilled and QoS classes follow from them, and how we pick the numbers.
tags: [kubernetes, resources, performance]
---

Every container in our clusters declares how much CPU and memory it needs. Get these numbers wrong and you get either
wasted nodes or pods that are slow, killed or evicted. This page is the "why"; copy-ready specs are in the
[pod examples](pod-examples/index.md), and the numbers go into the chart through [Helm values](helm-charts.md).

## Units

| Resource | Unit | Examples |
|---|---|---|
| CPU | cores; `m` = millicores (1/1000 of a core) | `250m` = a quarter of a core, `1` = one core, `1.5` = `1500m` |
| Memory | bytes with binary suffixes | `256Mi`, `1Gi` (`Mi` = 2^20 bytes, `M` = 10^6 bytes) |

**Trap:** `400m` for memory means 0.4 bytes, not 400 megabytes. Memory is always `Mi` or `Gi`.

## What each setting does

| | Request | Limit |
|---|---|---|
| **CPU** | The scheduler places the pod only on a node with this much unreserved CPU. Under contention the container gets at least this share. | A hard ceiling enforced per scheduling period (CFS quota). Above it the container is **throttled** - it waits, even when the node is idle. |
| **Memory** | The scheduler places the pod only where this much memory is unreserved. | Exceeding it gets the container **OOMKilled** (exit code 137) and restarted. |

Two different failure modes:

- **CPU throttling** is silent: latency grows, nothing restarts. Look for it in `container_cpu_cfs_throttled_periods_total` divided by `container_cpu_cfs_periods_total`.
- **OOMKilled** is loud: `kubectl describe pod` shows `Last State: Terminated, Reason: OOMKilled`, and the restart count goes up.

## QoS classes

Kubernetes puts every pod in a quality-of-service class based on its requests and limits:

| Class | When | Under node memory pressure |
|---|---|---|
| **Guaranteed** | every container has CPU and memory requests equal to its limits | evicted last |
| **Burstable** | at least one container has a request or limit, but not Guaranteed | evicted after BestEffort |
| **BestEffort** | no requests or limits at all | evicted first |

When a node runs short of memory, the kubelet evicts BestEffort pods first, then Burstable pods that use more than
they requested, and Guaranteed pods last.

## Our default policy

1. **Always set a CPU request.** It is what the scheduler and the autoscaler work from.
2. **Memory request equals memory limit.** Memory cannot be taken back from a process the way CPU can, so a pod that uses more than it requested is the first to be evicted. Equal numbers make the behaviour predictable.
3. **No CPU limit for latency-sensitive services** (APIs). A limit throttles the service even when the node has spare CPU. Batch jobs and noisy workers do get a CPU limit, so they cannot starve their neighbours.
4. **Without a CPU limit, tell the runtime how many cores to plan for.** Runtimes size thread pools and GC from the CPU limit; with no limit they see every core of the node. Set the processor count explicitly - see the [.NET](pod-examples/dotnet.md) and [Java](pod-examples/java.md) examples.
5. **Never BestEffort** in shared clusters. The namespace `LimitRange` adds defaults if you forget, but they are generic and probably wrong for you.

## Picking the numbers from metrics

Start with a guess, run under realistic load for a few days, then read the dashboards:

| Number | Take | Metric |
|---|---|---|
| CPU request | the 90th-95th percentile of usage | `rate(container_cpu_usage_seconds_total[5m])` |
| Memory request = limit | the peak working set **plus 20-30 % headroom** | `container_memory_working_set_bytes` |
| CPU limit (workers only) | 2-4x the request | throttling ratio stays near zero |

- `kubectl top pod -n <namespace>` gives a quick look, but only a current value.
- The **Vertical Pod Autoscaler** in recommendation mode (`updateMode: "Off"`) suggests numbers without touching the pods - a good second opinion.
- Re-check after every runtime upgrade; garbage collector defaults change between versions.

## Example: a .NET API

```yaml
resources:
  requests:
    cpu: 250m
    memory: 512Mi
  limits:
    memory: 512Mi
```

What the runtime does with this:

- The .NET garbage collector reads the container's memory limit and, by default, caps the GC heap at **75 % of it** (here about 384 Mi). The rest is for the runtime itself, native code and thread stacks.
- ASP.NET Core uses **Server GC**; since .NET 9 it adapts the number of heaps to the load (DATAS), so it no longer reserves a heap per core in small containers.
- With no CPU limit, `Environment.ProcessorCount` is the node's core count - set `DOTNET_PROCESSOR_COUNT` to match your request rounded up.

The full spec with environment variables and probes is the [.NET pod example](pod-examples/dotnet.md).
