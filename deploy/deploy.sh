#!/usr/bin/env bash
# Build the image, push it to your registry and deploy it with Helm - per environment (dev, staging, prod).
#
#   deploy/deploy.sh use staging          # the default environment from now on (kept in deploy/.current-env)
#   deploy/deploy.sh release              # build + push + deploy to the current environment
#   deploy/deploy.sh build prod           # one step, for a named environment
#
# Settings per environment: deploy/env/<env>.env (registry, kube context, namespace, values file).
# Secrets: deploy/env/<env>.secrets.env (ignored by git), or a Secret already in the cluster (values-<env>.yaml).
# Needs docker; deploy, status and rollback need helm too. Your default kubectl context is never changed.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/.." && pwd)"
chart="$here/helm/sddwiki"
current_file="$here/.current-env"

die() { echo "error: $*" >&2; exit 1; }
say() { printf '\033[1m==> %s\033[0m\n' "$*"; }

usage() {
  cat <<'EOF'
Usage: deploy/deploy.sh <command> [env] [args]

  use <env>            make <env> the default environment (dev, staging, prod)
  env [env]            show the settings and the image tag that would be used
  build [env]          build the image for the environment's platform
  push [env]           push the built image to the registry
  deploy [env]         helm upgrade --install with that image, wait until it is ready
  release [env]        build, push and deploy
  template [env]       print the manifests helm would apply (nothing is sent to the cluster)
  status [env]         release status and history
  rollback [env] [rev] go back to the previous (or the given) helm revision

Overrides for one run: IMAGE_TAG=..., REGISTRY=..., KUBE_CONTEXT=..., NAMESPACE=..., PLATFORM=...
EOF
}

envs() { (cd "$here/env" && ls ./*.env 2>/dev/null | sed 's|^\./||; s|\.env$||' | tr '\n' ' '); }

# the environment: the argument, else deploy/.current-env, else dev
pick_env() {
  local e="${1:-}"
  [ -n "$e" ] || { [ -f "$current_file" ] && e="$(tr -d '[:space:]' < "$current_file")"; }
  [ -n "$e" ] || e=dev
  [[ "$e" =~ ^[a-z0-9-]+$ ]] && [ -f "$here/env/$e.env" ] || die "no environment '$e' (deploy/env/$e.env); there are: $(envs)"
  PICKED="$e"
}

# KEY=VALUE lines of a file; a variable already set in the shell wins
load_env_file() {
  local file="$1" key value
  while IFS= read -r line || [ -n "$line" ]; do
    line="${line%$'\r'}"
    [[ "$line" =~ ^[[:space:]]*(#|$) ]] && continue
    key="${line%%=*}"; value="${line#*=}"
    [[ "$key" =~ ^[A-Z_][A-Z0-9_]*$ ]] || die "$file: bad line: $line"
    [ -n "${!key+x}" ] || export "$key=$value"
  done < "$file"
}

load() {
  ENV_NAME="$1"
  load_env_file "$here/env/$ENV_NAME.env"
  for v in REGISTRY KUBE_CONTEXT NAMESPACE RELEASE VALUES PLATFORM; do
    [ -n "${!v:-}" ] || die "deploy/env/$ENV_NAME.env: $v is empty"
  done
  [ -f "$chart/$VALUES" ] || die "no values file deploy/helm/sddwiki/$VALUES"
  IMAGE_TAG="${IMAGE_TAG:-$(default_tag)}"
  IMAGE="$REGISTRY:$IMAGE_TAG"
}

dirty() { [ -n "$(git -C "$root" status --porcelain 2>/dev/null)" ]; }

# the commit; a tree with uncommitted changes gets -dirty-<time>, so it never takes the name of a real commit
default_tag() {
  local sha
  sha="$(git -C "$root" rev-parse --short=12 HEAD 2>/dev/null)" || die "not a git repository - give IMAGE_TAG"
  if dirty; then echo "$sha-dirty-$(date -u +%Y%m%d%H%M%S)"; else echo "$sha"; fi
}

# staging and prod get only images of committed code
guard_clean() {
  if [ "$ENV_NAME" != dev ] && [[ "$IMAGE_TAG" == *-dirty-* ]]; then
    die "uncommitted changes: $ENV_NAME gets only images of a commit (commit first, or give IMAGE_TAG of a pushed image)"
  fi
  [ "$IMAGE_TAG" != latest ] || die "the tag 'latest' says nothing about the code - use a commit"
}

need() { command -v "$1" >/dev/null 2>&1 || die "$1 is not installed (${2:-})"; }

cmd_use() {
  pick_env "${1:?give the environment: $(envs)}"
  echo "$PICKED" > "$current_file"
  say "default environment: $PICKED"
  cmd_env "$PICKED"
}

cmd_env() {
  pick_env "${1:-}"; load "$PICKED"
  cat <<EOF
environment  $ENV_NAME$( [ -f "$current_file" ] && [ "$(cat "$current_file")" = "$ENV_NAME" ] && echo " (default)")
image        $IMAGE
platform     $PLATFORM
cluster      $KUBE_CONTEXT
namespace    $NAMESPACE
release      $RELEASE
values       deploy/helm/sddwiki/values.yaml + $VALUES
secrets      $( [ -f "$here/env/$ENV_NAME.secrets.env" ] && echo "deploy/env/$ENV_NAME.secrets.env (the chart makes the Secret)" || echo "no deploy/env/$ENV_NAME.secrets.env: $VALUES must name a Secret in the cluster (secret.existingSecret)")
EOF
}

cmd_build() {
  pick_env "${1:-}"; load "$PICKED"
  guard_clean
  need docker "https://docs.docker.com/get-docker/"
  say "build $IMAGE for $PLATFORM"
  docker buildx build \
    --platform "$PLATFORM" \
    --tag "$IMAGE" \
    --label "org.opencontainers.image.revision=$(git -C "$root" rev-parse HEAD 2>/dev/null || echo unknown)" \
    --label "org.opencontainers.image.created=$(date -u +%Y-%m-%dT%H:%M:%SZ)" \
    --label "org.opencontainers.image.title=sdd-wiki" \
    --load \
    "$root"
}

cmd_push() {
  pick_env "${1:-}"; load "$PICKED"
  guard_clean
  need docker
  docker image inspect "$IMAGE" >/dev/null 2>&1 || die "no local image $IMAGE - run: deploy/deploy.sh build $ENV_NAME"
  say "push $IMAGE"
  docker push "$IMAGE" || die "push failed - logged in? docker login ${REGISTRY%%/*}"
}

# helm arguments shared by deploy and template; a secrets file becomes a temporary values file (never on the command line)
helm_args() {
  HELM_ARGS=(--namespace "$NAMESPACE" -f "$chart/values.yaml" -f "$chart/$VALUES"
    --set-string "image.repository=$REGISTRY" --set-string "image.tag=$IMAGE_TAG")
  local secrets="$here/env/$ENV_NAME.secrets.env"
  if [ -f "$secrets" ]; then
    [ "$ENV_NAME" != prod ] || echo "warning: prod reads secrets from a local file - a Secret in the cluster is safer" >&2
    ( unset DB_CONNECTION_STRING OWNER_PASSWORD; load_env_file "$secrets"
      [ -n "${DB_CONNECTION_STRING:-}" ] || die "$secrets: DB_CONNECTION_STRING is empty"
      yaml() { local s="${1//\\/\\\\}"; printf '"%s"' "${s//\"/\\\"}"; }
      umask 077
      printf 'secret:\n  existingSecret: ""\n  connectionString: %s\n  ownerPassword: %s\n' \
        "$(yaml "$DB_CONNECTION_STRING")" "$(yaml "${OWNER_PASSWORD:-}")" > "$SECRET_VALUES" ) || exit 1
    HELM_ARGS+=(-f "$SECRET_VALUES")
  fi
}

with_secret_file() {
  SECRET_VALUES="$(mktemp)"
  trap 'rm -f "$SECRET_VALUES"' EXIT
}

cmd_template() {
  pick_env "${1:-}"; load "$PICKED"
  need helm "https://helm.sh/docs/intro/install/"
  with_secret_file
  helm_args
  helm template "$RELEASE" "$chart" "${HELM_ARGS[@]}"
}

cmd_deploy() {
  pick_env "${1:-}"; load "$PICKED"
  guard_clean
  need helm "https://helm.sh/docs/intro/install/"
  if [ "$ENV_NAME" = prod ] && [ -z "${YES:-}" ]; then
    [ -t 0 ] || die "deploying to prod needs a terminal to confirm (or YES=1)"
    read -r -p "Deploy $IMAGE to prod ($KUBE_CONTEXT/$NAMESPACE)? Type 'prod' to go on: " answer
    [ "$answer" = prod ] || die "stopped"
  fi
  with_secret_file
  helm_args
  say "deploy $IMAGE to $KUBE_CONTEXT/$NAMESPACE (release $RELEASE)"
  helm upgrade --install "$RELEASE" "$chart" "${HELM_ARGS[@]}" \
    --kube-context "$KUBE_CONTEXT" --create-namespace --wait --timeout 10m --history-max 10
}

cmd_release() {
  pick_env "${1:-}"; local e="$PICKED"
  # one tag for all three steps, even if the clock moves on (a dirty dev tree has the time in it)
  load "$e"; export IMAGE_TAG
  cmd_build "$e"; cmd_push "$e"; cmd_deploy "$e"
}

cmd_status() {
  pick_env "${1:-}"; load "$PICKED"
  need helm
  helm status "$RELEASE" --namespace "$NAMESPACE" --kube-context "$KUBE_CONTEXT"
  helm history "$RELEASE" --namespace "$NAMESPACE" --kube-context "$KUBE_CONTEXT" --max 10
}

cmd_rollback() {
  pick_env "${1:-}"; load "$PICKED"
  need helm
  say "rollback $RELEASE in $KUBE_CONTEXT/$NAMESPACE${2:+ to revision $2}"
  helm rollback "$RELEASE" ${2:+"$2"} --namespace "$NAMESPACE" --kube-context "$KUBE_CONTEXT" --wait --timeout 10m
}

command="${1:-}"; shift || true
case "$command" in
  use) cmd_use "$@" ;;
  env) cmd_env "$@" ;;
  build) cmd_build "$@" ;;
  push) cmd_push "$@" ;;
  deploy) cmd_deploy "$@" ;;
  release) cmd_release "$@" ;;
  template) cmd_template "$@" ;;
  status) cmd_status "$@" ;;
  rollback) cmd_rollback "$@" ;;
  ""|-h|--help|help) usage ;;
  *) usage >&2; exit 2 ;;
esac
