# Deploy to Kubernetes

A Helm chart and one bash script: build the image, push it to your own registry and deploy it to an environment
(dev, staging, prod). PostgreSQL runs outside the chart - a managed database or your own server.

```
deploy/
  deploy.sh                 build, push, deploy, switch the environment
  env/<env>.env             settings per environment (registry, kube context, namespace, values file) - in git
  env/<env>.secrets.env     connection string and owner password - NOT in git (copy env/secrets.env-sample)
  helm/sddwiki/             the chart: values.yaml + values-dev.yaml, values-staging.yaml, values-prod.yaml
```

## Quick start

```bash
# 1. once: your registry and cluster in deploy/env/dev.env (REGISTRY, KUBE_CONTEXT, NAMESPACE)
docker login registry.example.com
cp deploy/env/secrets.env-sample deploy/env/dev.secrets.env   # then fill it in

# 2. the default environment, then everything in one go
deploy/deploy.sh use dev
deploy/deploy.sh release          # build + push + deploy, waits until the pod is ready

# other environments: name them, or switch the default
deploy/deploy.sh release staging
deploy/deploy.sh use prod && deploy/deploy.sh env
```

| Command | What it does |
|---|---|
| `use <env>` | makes `<env>` the default (kept in `deploy/.current-env`, not in git) |
| `env [env]` | shows the image, cluster, namespace and where the secrets come from |
| `build [env]` | `docker buildx build` for the environment's platform (`PLATFORM`, default `linux/amd64`) |
| `push [env]` | `docker push` to `REGISTRY` |
| `deploy [env]` | `helm upgrade --install --wait` with that image; prod asks you to type `prod` (or `YES=1`) |
| `release [env]` | build, push and deploy with one tag |
| `template [env]` | prints the manifests helm would apply; nothing goes to the cluster |
| `status [env]`, `rollback [env] [rev]` | helm status and history; back to the previous or a given revision |

The script passes the environment's context to helm (`--kube-context`); your default kubectl context is never
changed. Any setting can be overridden for one run: `REGISTRY=registry.my.lan/sdd-wiki deploy/deploy.sh push dev`.

## Image tags

The tag is the git commit (`504a845535a5`). A tree with uncommitted changes gets `<commit>-dirty-<time>`, so it never
takes the name of a real commit - and only dev accepts such an image: staging and prod refuse it, and the tag
`latest`. To deploy an image already in the registry without building: `IMAGE_TAG=504a845535a5 deploy/deploy.sh deploy prod`.

## Secrets

The pod needs a Secret with two keys: `connection-string` (the database and its user must exist; the Migrator creates
the tables) and `owner-password` (the first account's starting password, used once on an empty database).

- **dev, staging:** `deploy/env/<env>.secrets.env`. The script turns it into a temporary values file (never on the
  command line, deleted afterwards) and the chart makes the Secret.
- **prod:** a Secret made in the cluster by whoever runs it, named in `values-prod.yaml` (`secret.existingSecret`):

  ```bash
  kubectl -n sddwiki create secret generic sddwiki-secrets \
    --from-literal=connection-string='Host=...;Database=sddwiki;Username=sddwiki;Password=...' \
    --from-literal=owner-password='...'
  ```

## What the chart runs

- **One Deployment, one pod.** The Migrator runs first as an init container from the same image (pending migrations,
  then the owner account on an empty database); the app starts only when it succeeds. Its log:
  `kubectl -n <ns> logs deploy/sddwiki -c migrate`.
- **Probes:** `/health/live` (startup, liveness) and `/health/ready` (database reachable and migrated).
- **Cookie keys** on a small volume (`persistence.keys`, kept after `helm uninstall`), so an upgrade does not sign
  everybody out. That volume is ReadWriteOnce, hence one replica and `strategy: Recreate` (a short break during an
  upgrade). More replicas need a ReadWriteMany volume and `RollingUpdate`.
- **Security:** non-root user 1654, read-only root file system (writable `/tmp` and the keys only), no capabilities,
  no service account token.
- **Behind the ingress** the app reads `X-Forwarded-*` (`forwardedHeaders: true`): the audit log shows the client's
  address and the sign-in cookie is marked secure on https.
- **Ingress** per environment (`ingress.host`, `ingress.className`, TLS secret from cert-manager in staging and prod).

Backups are set on the Backups screen (S3 target, its secret encrypted in the database); `backups.defaults` only
prefills that form. Sign-in through an identity provider is set on the Settings screen.

Before the first real deploy, set in `env/<env>.env` and `values-<env>.yaml` what is `example.com` now: the registry,
the kube context and the hosts.
