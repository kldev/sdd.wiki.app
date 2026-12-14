---
title: "Pod example: queue worker"
summary: A background worker without HTTP traffic - no Service, a heartbeat probe, a CPU limit, scaling on queue length and graceful stop; plus when to use a Job or CronJob instead.
tags: [kubernetes, worker, examples, keda]
---

A worker takes messages from a queue (RabbitMQ here) and processes them. It serves no traffic, so it has **no Service
and no Ingress**. The example is a .NET worker; the same shape fits [Java](java.md) and [Node.js](nodejs.md) - take
the runtime settings from their pages.

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: invoice-worker
spec:
  selector:
    matchLabels:
      app: invoice-worker
  template:
    metadata:
      labels:
        app: invoice-worker
    spec:
      terminationGracePeriodSeconds: 120
      securityContext:
        runAsNonRoot: true
        runAsUser: 1654
        seccompProfile:
          type: RuntimeDefault
      containers:
        - name: worker
          image: registry.example.internal/invoice-worker:1.9.0
          env:
            - name: DOTNET_PROCESSOR_COUNT
              value: "1"
            - name: Worker__HeartbeatFile
              value: /tmp/heartbeat
            - name: RABBITMQ_HOST
              valueFrom:
                secretKeyRef:
                  name: invoice-worker
                  key: rabbitmq-uri
          resources:
            requests:
              cpu: 250m
              memory: 384Mi
            limits:
              cpu: "1"
              memory: 384Mi
          livenessProbe:
            exec:
              command:
                - sh
                - -c
                - test -n "$(find /tmp/heartbeat -mmin -2 2>/dev/null)"
            initialDelaySeconds: 30
            periodSeconds: 30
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

- **No Service, no Ingress, no readiness probe** - nothing routes traffic to a worker, so "ready" means nothing.
- **Liveness from a heartbeat file** - the processing loop touches `/tmp/heartbeat` after every message and at least once a minute when the queue is empty. The probe restarts the pod when the file is older than two minutes, which catches a loop that hangs. It needs `sh` and `find` in the image; with a distroless image, expose a tiny health port instead and use `httpGet`.
- **Or no liveness probe at all** - a worker that crashes on every fatal error and is restarted by Kubernetes may not need one. A wrong probe that restarts busy workers is worse than none.
- **A CPU limit** - unlike APIs, workers get one: a burst of messages must not starve the services on the same node.
- `terminationGracePeriodSeconds: 120` - on `SIGTERM` the worker stops taking new messages, finishes the one in hand and acknowledges it. Pick the longest normal processing time plus a margin. Unacknowledged messages go back to the queue, so the handler must be idempotent anyway.
- No `replicas` - KEDA (below) owns the count. Setting it in the Deployment would fight the autoscaler on every deploy.

## Scaling on queue length (KEDA)

The CPU of a worker says little about how far behind it is; the queue does. [KEDA](https://keda.sh) scales the
Deployment on the number of waiting messages:

```yaml
apiVersion: keda.sh/v1alpha1
kind: ScaledObject
metadata:
  name: invoice-worker
spec:
  scaleTargetRef:
    name: invoice-worker
  minReplicaCount: 1
  maxReplicaCount: 10
  triggers:
    - type: rabbitmq
      metadata:
        protocol: amqp
        queueName: invoices
        mode: QueueLength
        value: "50"
        hostFromEnv: RABBITMQ_HOST
```

`value: "50"` means about one replica per 50 waiting messages, between 1 and 10. `minReplicaCount: 0` is possible
when a cold start is acceptable. Without KEDA, a plain `HorizontalPodAutoscaler` on CPU is the fallback.

## Deployment, Job or CronJob

| The work | Use | Why |
|---|---|---|
| Messages arrive all the time | **Deployment** (this page) | long-running consumer, scaled on the queue |
| A one-off task: migration, backfill, import | **Job** | runs to completion, retries on failure, then stops |
| A task on a schedule: nightly report, cleanup | **CronJob** | creates a Job at each scheduled time |

```yaml
apiVersion: batch/v1
kind: CronJob
metadata:
  name: invoice-reminders
spec:
  schedule: "0 6 * * 1-5"
  timeZone: Europe/Warsaw
  concurrencyPolicy: Forbid
  successfulJobsHistoryLimit: 3
  failedJobsHistoryLimit: 3
  jobTemplate:
    spec:
      backoffLimit: 2
      activeDeadlineSeconds: 1800
      ttlSecondsAfterFinished: 86400
      template:
        spec:
          restartPolicy: Never
          securityContext:
            runAsNonRoot: true
            runAsUser: 1654
          containers:
            - name: reminders
              image: registry.example.internal/invoice-worker:1.9.0
              args: ["send-reminders"]
              resources:
                requests:
                  cpu: 250m
                  memory: 256Mi
                limits:
                  cpu: "1"
                  memory: 256Mi
```

- `concurrencyPolicy: Forbid` - if yesterday's run is still going, today's is skipped instead of running twice.
- `activeDeadlineSeconds` - a stuck run is stopped after 30 minutes.
- `ttlSecondsAfterFinished` - finished Jobs and their pods are cleaned up after a day.

## As Helm values

```yaml
resources:
  requests:
    cpu: 250m
    memory: 384Mi
  limits:
    cpu: "1"
    memory: 384Mi

terminationGracePeriodSeconds: 120

heartbeat:
  file: /tmp/heartbeat
  maxAgeMinutes: 2

autoscaling:
  keda:
    enabled: true
    queueName: invoices
    messagesPerReplica: 50
    minReplicas: 1
    maxReplicas: 10
```

See [Helm charts](../helm-charts.md) for the layout and [requests and limits](../requests-and-limits.md) for why
workers, unlike APIs, get a CPU limit.
