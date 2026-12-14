---
title: "Pod example: .NET API"
summary: Deployment for an ASP.NET Core API - resources, GC settings, probes, security context and graceful shutdown.
tags: [kubernetes, dotnet, examples]
---

An ASP.NET Core service on .NET 10 or 11, image built from `mcr.microsoft.com/dotnet/aspnet`. Version choice is on
[.NET 10 and 11](../../dotnet/dotnet-10-and-11.md).

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: orders-api
spec:
  replicas: 2
  selector:
    matchLabels:
      app: orders-api
  template:
    metadata:
      labels:
        app: orders-api
    spec:
      terminationGracePeriodSeconds: 30
      securityContext:
        runAsNonRoot: true
        runAsUser: 1654
        seccompProfile:
          type: RuntimeDefault
      containers:
        - name: api
          image: registry.example.internal/orders-api:1.4.2
          ports:
            - name: http
              containerPort: 8080
          env:
            - name: ASPNETCORE_HTTP_PORTS
              value: "8080"
            - name: DOTNET_PROCESSOR_COUNT
              value: "1"
            - name: DOTNET_GCHeapHardLimitPercent
              value: "0x46"
          resources:
            requests:
              cpu: 250m
              memory: 512Mi
            limits:
              memory: 512Mi
          startupProbe:
            httpGet:
              path: /health/live
              port: http
            periodSeconds: 2
            failureThreshold: 30
          livenessProbe:
            httpGet:
              path: /health/live
              port: http
            periodSeconds: 10
          readinessProbe:
            httpGet:
              path: /health/ready
              port: http
            periodSeconds: 5
          securityContext:
            allowPrivilegeEscalation: false
            readOnlyRootFilesystem: true
            capabilities:
              drop: [ALL]
          volumeMounts:
            - name: tmp
              mountPath: /tmp
      volumes:
        - name: tmp
          emptyDir: {}
```

## Why

- `runAsUser: 1654` - the official .NET images ship a non-root user `app` with this id.
- `ASPNETCORE_HTTP_PORTS: 8080` - the default port of the .NET images; stated here so nobody has to guess.
- `DOTNET_PROCESSOR_COUNT: 1` - we set no CPU limit, so without this the runtime sees every core of the node and sizes the thread pool and GC for it. Use the CPU request rounded up.
- `DOTNET_GCHeapHardLimitPercent: 0x46` - the GC heap may use 70 % of the memory limit. Without it the default is 75 %; lower it when the service uses a lot of native memory (image processing, large gRPC buffers). **The value is hexadecimal**: `0x46` is 70, `0x32` is 50. Writing `70` would mean 112 %.
- **Server GC** is the ASP.NET Core default; since .NET 9 it adapts the number of heaps to the load (DATAS), so it suits small containers. Switch to Workstation GC (`DOTNET_gcServer=0`) only for tiny sidecars below ~256 Mi.
- **Probes** map to `app.MapHealthChecks("/health/live", …)` with no dependency checks and `/health/ready` with the database check. The `startupProbe` gives a cold start up to 60 s before liveness counts.
- `/tmp` as `emptyDir` - the root filesystem is read-only; ASP.NET Core and some libraries write temp files.
- **Graceful shutdown** - on `SIGTERM` the host stops taking requests and waits for running ones up to `HostOptions.ShutdownTimeout` (30 s by default), which fits the grace period.

## As Helm values

```yaml
resources:
  requests:
    cpu: 250m
    memory: 512Mi
  limits:
    memory: 512Mi

env:
  ASPNETCORE_HTTP_PORTS: "8080"
  DOTNET_PROCESSOR_COUNT: "1"
  DOTNET_GCHeapHardLimitPercent: "0x46"

probes:
  live: /health/live
  ready: /health/ready

podSecurityContext:
  runAsNonRoot: true
  runAsUser: 1654
```

The template side is on [Helm charts](../helm-charts.md); why the numbers look like this is on
[requests and limits](../requests-and-limits.md).
