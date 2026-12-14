---
title: "Pod example: Node.js"
summary: Deployment for a Node.js server - heap below the memory limit, one process per pod, SIGTERM handling and probes.
tags: [kubernetes, nodejs, examples]
---

A Node.js HTTP server, for example the SSR server of our [TanStack Start front end](../../frontend/tanstack-start-ssr.md),
on the current Node.js LTS with the official `node` image.

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: web
spec:
  replicas: 2
  selector:
    matchLabels:
      app: web
  template:
    metadata:
      labels:
        app: web
    spec:
      terminationGracePeriodSeconds: 30
      securityContext:
        runAsNonRoot: true
        runAsUser: 1000
        seccompProfile:
          type: RuntimeDefault
      containers:
        - name: web
          image: registry.example.internal/web:2.8.0
          command: ["node", ".output/server/index.mjs"]
          ports:
            - name: http
              containerPort: 3000
          env:
            - name: NODE_ENV
              value: production
            - name: PORT
              value: "3000"
            - name: NODE_OPTIONS
              value: --max-old-space-size=384
          resources:
            requests:
              cpu: 200m
              memory: 512Mi
            limits:
              memory: 512Mi
          lifecycle:
            preStop:
              sleep:
                seconds: 5
          livenessProbe:
            httpGet:
              path: /healthz
              port: http
            periodSeconds: 10
          readinessProbe:
            httpGet:
              path: /readyz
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

- `--max-old-space-size=384` (megabytes) - caps the V8 heap at 75 % of the 512 Mi limit. Do not rely on the default heap size: set it explicitly and keep room for buffers, native modules and the rest of the process. Without the cap, V8 may grow the heap past the limit and the pod gets OOMKilled instead of collecting garbage.
- `command: ["node", …]`, not `npm start` - npm runs the server as a child process and does not reliably pass `SIGTERM` on, so the server is killed after the grace period instead of shutting down.
- **One process per pod** - no `cluster` module or PM2 inside the container. Kubernetes replicas are the process manager; more CPU means more pods.
- `runAsUser: 1000` - the official `node` image has a non-root user `node` with this id.
- `preStop` sleep of 5 s - gives the Service and the ingress time to stop sending new requests before the server closes. The built-in `sleep` action needs no shell in the image (it is on by default in current Kubernetes versions; older clusters need `exec` with `sleep` instead).
- `/healthz` and `/readyz` - liveness answers from the process alone; readiness may check what the server depends on.

## Handling SIGTERM in the server

```js
const server = app.listen(process.env.PORT ?? 3000)

process.on('SIGTERM', () => {
  // stop accepting connections, let running requests finish, then exit
  server.close(() => process.exit(0))
  // hard stop before Kubernetes does it for us
  setTimeout(() => process.exit(1), 20_000).unref()
})
```

The 5 s `preStop` plus the 20 s close must stay under the 30 s grace period.

## As Helm values

```yaml
resources:
  requests:
    cpu: 200m
    memory: 512Mi
  limits:
    memory: 512Mi

env:
  NODE_ENV: production
  PORT: "3000"
  NODE_OPTIONS: --max-old-space-size=384

preStopSleepSeconds: 5

podSecurityContext:
  runAsNonRoot: true
  runAsUser: 1000
```

Change `--max-old-space-size` together with the memory limit - the [requests and limits](../requests-and-limits.md)
page explains how to pick both.
