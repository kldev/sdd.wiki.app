---
title: Kubernetes basics for developers
summary: The handful of Kubernetes objects a service needs - Deployment, Service, Ingress, ConfigMap, Secret and probes.
tags: [kubernetes, onboarding]
---

You do not need to run a cluster to ship to one. You need to know the few objects your service is made of and how
they fit together. We never apply these by hand in shared clusters: they come from a [Helm chart](helm-charts.md).

## The picture

```text
Ingress (orders.apps.example.internal)
   └─> Service orders-api (stable name and port)
          └─> Pods with label app=orders-api   <── created and replaced by the Deployment
                 └─> container: image, env from ConfigMap and Secret, probes, resources
```

## Deployment

Keeps the requested number of identical pods running and replaces them gradually on every change.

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
  strategy:
    type: RollingUpdate
    rollingUpdate:
      maxUnavailable: 0
      maxSurge: 1
  template:
    metadata:
      labels:
        app: orders-api
    spec:
      containers:
        - name: api
          image: registry.example.internal/orders-api:1.4.2
          ports:
            - name: http
              containerPort: 8080
          envFrom:
            - configMapRef:
                name: orders-api
            - secretRef:
                name: orders-api
```

- **Image tags are versions**, never `latest` - a rollback must mean something.
- `maxUnavailable: 0` keeps full capacity during a rollout; it needs room for one extra pod.

## Service

A stable name and port in front of changing pods. Other services call `http://orders-api` inside the namespace.

```yaml
apiVersion: v1
kind: Service
metadata:
  name: orders-api
spec:
  selector:
    app: orders-api
  ports:
    - name: http
      port: 80
      targetPort: http
```

## Ingress

Brings outside HTTP traffic to a Service by host and path. TLS certificates are issued by the platform.

```yaml
apiVersion: networking.k8s.io/v1
kind: Ingress
metadata:
  name: orders-api
spec:
  ingressClassName: nginx
  tls:
    - hosts: [orders.apps.example.internal]
      secretName: orders-api-tls
  rules:
    - host: orders.apps.example.internal
      http:
        paths:
          - path: /
            pathType: Prefix
            backend:
              service:
                name: orders-api
                port:
                  name: http
```

## ConfigMap and Secret

Configuration lives outside the image, so the same image runs in every environment.

- **ConfigMap** - plain settings: log level, URLs of other services, feature switches.
- **Secret** - passwords, keys, connection strings. They are only base64-encoded in the API, not encrypted for you: access is limited by RBAC, and the values themselves come from the vault, never from Git.

```yaml
apiVersion: v1
kind: ConfigMap
metadata:
  name: orders-api
data:
  Logging__LogLevel__Default: Information
  Payments__BaseUrl: http://payments-api
```

`envFrom` turns every key into an environment variable; in .NET `__` maps to `:` in configuration.

## Probes

Kubernetes asks the container three different questions - use the right endpoint for each.

| Probe | Question | When it fails |
|---|---|---|
| `startupProbe` | Has it finished starting? | Other probes wait; after the threshold the container is restarted |
| `livenessProbe` | Is the process stuck? | The container is **restarted** |
| `readinessProbe` | Can it take traffic now? | The pod is **removed from the Service**, not restarted |

Rules we follow:

- **Liveness checks only the process itself.** Never the database: a database outage would restart every pod at once and make things worse.
- **Readiness may check dependencies** that the service cannot work without.
- **Slow starters** (JVM, large caches) get a `startupProbe` instead of a long `initialDelaySeconds`.

Concrete probe settings per runtime are in the [pod examples](pod-examples/index.md); how much CPU and memory to ask
for is on [requests and limits](requests-and-limits.md).
