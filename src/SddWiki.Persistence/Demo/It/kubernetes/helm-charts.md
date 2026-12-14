---
title: Helm charts
summary: How our charts are laid out, how values differ per environment and a full example for a .NET API.
tags: [kubernetes, helm, deployment]
---

Every service ships with a Helm chart in its repository, under `deploy/chart/`. The chart is the only way the service
reaches a shared cluster: CI renders it with the values of the target environment and installs it.

## Layout

```text
deploy/chart/
├── Chart.yaml            name, chart version, app version
├── values.yaml           defaults - safe for a developer cluster
├── values-staging.yaml   only what differs on staging
├── values-prod.yaml      only what differs in production
└── templates/
    ├── _helpers.tpl      names and labels used by every template
    ├── deployment.yaml
    ├── service.yaml
    ├── ingress.yaml
    └── configmap.yaml
```

`Chart.yaml`

```yaml
apiVersion: v2
name: orders-api
description: Orders API
type: application
version: 0.7.0        # the chart itself - bump on every template change
appVersion: "1.4.2"   # the image tag it deploys by default
```

## Values: defaults plus a small file per environment

`values.yaml` holds everything with sensible defaults. The environment files contain **only the differences** - if
`values-prod.yaml` grows to the size of `values.yaml`, something is wrong.

`values.yaml`

```yaml
replicaCount: 1

image:
  repository: registry.example.internal/orders-api
  tag: ""            # empty = Chart.appVersion

ingress:
  enabled: false
  host: ""

config:
  Logging__LogLevel__Default: Information

resources:
  requests:
    cpu: 100m
    memory: 256Mi
  limits:
    memory: 256Mi
```

`values-prod.yaml`

```yaml
replicaCount: 3

ingress:
  enabled: true
  host: orders.apps.example.internal

config:
  Logging__LogLevel__Default: Warning

resources:
  requests:
    cpu: 250m
    memory: 512Mi
  limits:
    memory: 512Mi
```

Why the resources look like that is explained on [requests and limits](requests-and-limits.md).

## The deployment template (.NET API)

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: {{ include "orders-api.fullname" . }}
  labels:
    {{- include "orders-api.labels" . | nindent 4 }}
spec:
  replicas: {{ .Values.replicaCount }}
  selector:
    matchLabels:
      {{- include "orders-api.selectorLabels" . | nindent 6 }}
  template:
    metadata:
      labels:
        {{- include "orders-api.selectorLabels" . | nindent 8 }}
      annotations:
        # a change in the ConfigMap rolls the pods; without it they keep the old values
        checksum/config: {{ include (print $.Template.BasePath "/configmap.yaml") . | sha256sum }}
    spec:
      containers:
        - name: api
          image: "{{ .Values.image.repository }}:{{ .Values.image.tag | default .Chart.AppVersion }}"
          ports:
            - name: http
              containerPort: 8080
          envFrom:
            - configMapRef:
                name: {{ include "orders-api.fullname" . }}
          readinessProbe:
            httpGet:
              path: /health/ready
              port: http
          livenessProbe:
            httpGet:
              path: /health/live
              port: http
          resources:
            {{- toYaml .Values.resources | nindent 12 }}
```

The full pod settings for .NET (GC, security context, graceful shutdown) are on the
[.NET pod example](pod-examples/dotnet.md); the same page shows the matching values.

## Commands

```bash
# check the chart and see exactly what would be applied
helm lint deploy/chart -f deploy/chart/values-prod.yaml
helm template orders-api deploy/chart -f deploy/chart/values-prod.yaml > rendered.yaml

# install or upgrade (what CI runs); --atomic rolls back when the pods do not become ready
helm upgrade --install orders-api deploy/chart \
  --namespace orders --create-namespace \
  -f deploy/chart/values-prod.yaml \
  --set image.tag=1.4.2 \
  --atomic --timeout 5m

# history and rollback
helm history orders-api -n orders
helm rollback orders-api 6 -n orders
```

## Rules

- **No secrets in values files.** Values are in Git. Secrets come from the vault into a Kubernetes Secret that the chart only references by name.
- **Render before you merge.** Paste the `helm template` diff into the pull request when templates change.
- Bump `version` on every chart change and `appVersion` on every release.
