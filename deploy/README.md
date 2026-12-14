# Deploy to Kubernetes

A Helm chart and one bash script: build the image, push it to your own registry and deploy it to the production
cluster. PostgreSQL runs outside the chart - a managed database or your own server.

```
deploy/
  deploy.sh                  build, push, deploy, status, rollback
  prod.env                   registry, kube context, namespace, host - in git, no secrets
  prod.secrets.env           connection string and owner password - NOT in git (copy prod.secrets.env-sample)
  helm/sddwiki/              the chart; values.yaml holds the production settings
```

## Quick start

```bash
# 1. once: your registry, cluster and host in deploy/prod.env, then log in to the registry
docker login registry.example.com

# 2. the secrets: a Secret in the cluster (below), or a local file
cp deploy/prod.secrets.env-sample deploy/prod.secrets.env    # then fill it in

# 3. commit, then everything in one go
deploy/deploy.sh env              # check what would be used
deploy/deploy.sh release          # build + push + deploy, waits until the pod is ready
```

| Command | What it does |
|---|---|
| `env` | shows the image, cluster, namespace, address and where the secrets come from |
| `build` | `docker buildx build` for the cluster's platform (`PLATFORM`, default `linux/amd64`) |
| `push` | `docker push` to `REGISTRY` |
| `deploy` | `helm upgrade --install --wait` with that image; asks first (`YES=1` skips) |
| `release` | build, push and deploy with one tag |
| `template` | prints the manifests helm would apply; nothing goes to the cluster |
| `status`, `rollback [rev]` | helm status and history; back to the previous or a given revision |

The script passes the context from `prod.env` to helm (`--kube-context`); your default kubectl context is never
changed. Any setting can be overridden for one run: `REGISTRY=registry.my.lan/sdd-wiki deploy/deploy.sh push`.

## Image tags

The tag is the git commit (`80ea8b1a2c3d`), so the image always names code that is in git: with uncommitted changes
the script stops, and the tag `latest` is refused. To deploy an image already in the registry without building
(e.g. go back to an older one): `IMAGE_TAG=80ea8b1a2c3d deploy/deploy.sh deploy`.

## Secrets

The pod needs a Secret with two keys: `connection-string` (the database and its user must exist; the Migrator creates
the tables) and `owner-password` (the first account's starting password, used once on an empty database).

- **A Secret in the cluster** (the default, nothing secret on a laptop): the chart uses `sddwiki-secrets`.

  ```bash
  kubectl -n sddwiki create secret generic sddwiki-secrets \
    --from-literal=connection-string='Host=...;Database=sddwiki;Username=sddwiki;Password=...' \
    --from-literal=owner-password='...'
  ```

- **Or `deploy/prod.secrets.env`:** when the file exists, the script turns it into a temporary values file (never on
  the command line, deleted afterwards) and the chart makes the Secret from it.

## What the chart runs

- **One Deployment, one pod.** The Migrator runs first as an init container from the same image (pending migrations,
  then the owner account on an empty database); the app starts only when it succeeds. Its log:
  `kubectl -n sddwiki logs deploy/sddwiki -c migrate`.
- **Probes:** `/health/live` (startup, liveness) and `/health/ready` (database reachable and migrated).
- **Cookie keys** on a small volume (`persistence.keys`, kept after `helm uninstall`), so an upgrade does not sign
  everybody out. That volume is ReadWriteOnce, hence one replica and `strategy: Recreate` (a short break during an
  upgrade). More replicas need a ReadWriteMany volume and `RollingUpdate`.
- **Security:** non-root user 1654, read-only root file system (writable `/tmp` and the keys only), no capabilities,
  no service account token.
- **Behind the ingress** the app reads `X-Forwarded-*` (`forwardedHeaders: true`): the audit log shows the client's
  address and the sign-in cookie is marked secure on https.
- **Ingress** on `HOST` with TLS from cert-manager (`cert-manager.io/cluster-issuer: letsencrypt`, secret
  `sddwiki-tls`); change `ingress` in `values.yaml` if the cluster does it differently.

The owner must change the starting password at the first sign-in (`owner.mustChangePassword`); people choose at least
10 characters (`passwords.minLength`). Backups are set on the Backups screen (S3 target, its secret encrypted in the
database); `backups.defaults` only prefills that form. Sign-in through an identity provider is set on the Settings
screen.
