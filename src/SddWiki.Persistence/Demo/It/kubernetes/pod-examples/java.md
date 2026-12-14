---
title: "Pod example: Java (JVM)"
summary: Deployment for a Spring Boot service - heap sized from the container limit, processor count, startup probe and graceful shutdown.
tags: [kubernetes, java, examples]
---

A Spring Boot 3 service on a current LTS JDK (21 or 25), image based on Eclipse Temurin.

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: billing-api
spec:
  replicas: 2
  selector:
    matchLabels:
      app: billing-api
  template:
    metadata:
      labels:
        app: billing-api
    spec:
      terminationGracePeriodSeconds: 45
      securityContext:
        runAsNonRoot: true
        runAsUser: 10001
        seccompProfile:
          type: RuntimeDefault
      containers:
        - name: api
          image: registry.example.internal/billing-api:3.2.0
          ports:
            - name: http
              containerPort: 8080
          env:
            - name: JAVA_TOOL_OPTIONS
              value: >-
                -XX:MaxRAMPercentage=75
                -XX:InitialRAMPercentage=50
                -XX:ActiveProcessorCount=2
                -XX:+ExitOnOutOfMemoryError
            - name: SERVER_SHUTDOWN
              value: graceful
            - name: SPRING_LIFECYCLE_TIMEOUT_PER_SHUTDOWN_PHASE
              value: 30s
          resources:
            requests:
              cpu: 500m
              memory: 1Gi
            limits:
              memory: 1Gi
          startupProbe:
            httpGet:
              path: /actuator/health/liveness
              port: http
            periodSeconds: 5
            failureThreshold: 36
          livenessProbe:
            httpGet:
              path: /actuator/health/liveness
              port: http
            periodSeconds: 10
          readinessProbe:
            httpGet:
              path: /actuator/health/readiness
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

- `-XX:MaxRAMPercentage=75` - the JVM reads the container memory limit, but by default gives the heap only **25 %** of it. 75 % suits a container that runs one JVM; the remaining quarter is for metaspace, thread stacks, the code cache and direct buffers, which all live outside the heap. Do not set `-Xmx` as well - it wins over the percentage and stops following the limit.
- `-XX:InitialRAMPercentage=50` - starts with a larger heap (the default is about 1.6 %), so the service does not spend its first minutes growing it.
- `-XX:ActiveProcessorCount=2` - we set no CPU limit, so the JVM would otherwise count the node's cores and size GC and fork-join threads for them. Two is also the minimum for which the JVM picks G1 instead of the Serial collector.
- `-XX:+ExitOnOutOfMemoryError` - a JVM that ran out of heap is in an unknown state; exiting lets Kubernetes restart it cleanly instead of serving errors.
- `JAVA_TOOL_OPTIONS` - read by every JVM in the container, no change to the image's entrypoint needed. The JVM prints "Picked up JAVA_TOOL_OPTIONS" at start, which makes it easy to check.
- `startupProbe` with 36 × 5 s - up to three minutes for a cold start before liveness counts. A long `initialDelaySeconds` would delay every restart instead.
- **Actuator probes** - Spring Boot exposes `/actuator/health/liveness` and `/readiness` when it detects Kubernetes.
- **Graceful shutdown** - `SERVER_SHUTDOWN=graceful` lets requests finish; the 30 s phase timeout plus the JVM's own stop must stay below the 45 s grace period.
- `runAsUser: 10001` - Temurin images run as root; our base image adds a user with this id.

## As Helm values

```yaml
resources:
  requests:
    cpu: 500m
    memory: 1Gi
  limits:
    memory: 1Gi

env:
  JAVA_TOOL_OPTIONS: "-XX:MaxRAMPercentage=75 -XX:InitialRAMPercentage=50 -XX:ActiveProcessorCount=2 -XX:+ExitOnOutOfMemoryError"
  SERVER_SHUTDOWN: graceful
  SPRING_LIFECYCLE_TIMEOUT_PER_SHUTDOWN_PHASE: 30s

terminationGracePeriodSeconds: 45

startupProbe:
  periodSeconds: 5
  failureThreshold: 36
```

How the values reach the template: [Helm charts](../helm-charts.md). Sizing the heap and the limit:
[requests and limits](../requests-and-limits.md).
