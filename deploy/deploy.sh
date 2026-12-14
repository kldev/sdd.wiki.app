#!/usr/bin/env bash
# Build the image, push it to your registry and deploy it to the production Kubernetes cluster with Helm.
#
#   deploy/deploy.sh release      # build + push + deploy
#   deploy/deploy.sh status
#
# Settings: deploy/prod.env (registry, kube context, namespace, host). Secrets: deploy/prod.secrets.env (ignored by
# git), or the Secret "sddwiki-secrets" already in the cluster. Needs docker; deploy, status and rollback need helm.
# Your default kubectl context is never changed.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/.." && pwd)"
chart="$here/helm/sddwiki"
secrets="$here/prod.secrets.env"

die() { echo "error: $*" >&2; exit 1; }
say() { printf '\033[1m==> %s\033[0m\n' "$*"; }

usage() {
  cat <<'EOF'
Usage: deploy/deploy.sh <command>

  env             show the image, cluster and where the secrets come from
  build           build the image for the cluster's platform
  push            push the built image to the registry
  deploy          helm upgrade --install with that image, wait until it is ready (asks first; YES=1 skips)
  release         build, push and deploy
  template        print the manifests helm would apply (nothing is sent to the cluster)
  status          release status and history
  rollback [rev]  go back to the previous (or the given) helm revision

Overrides for one run: IMAGE_TAG=..., REGISTRY=..., KUBE_CONTEXT=..., NAMESPACE=..., HOST=..., PLATFORM=...
EOF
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

# the commit; uncommitted changes are refused, so a tag always names code that is in git
default_tag() {
  git -C "$root" rev-parse --git-dir >/dev/null 2>&1 || die "not a git repository - give IMAGE_TAG"
  [ -z "$(git -C "$root" status --porcelain)" ] || die "uncommitted changes: commit first (or give IMAGE_TAG of an image already pushed)"
  git -C "$root" rev-parse --short=12 HEAD
}

load_settings() {
  load_env_file "$here/prod.env"
  for v in REGISTRY KUBE_CONTEXT NAMESPACE RELEASE HOST PLATFORM; do
    [ -n "${!v:-}" ] || die "deploy/prod.env: $v is empty"
  done
  if [ -z "${IMAGE_TAG:-}" ]; then IMAGE_TAG="$(default_tag)" || exit 1; fi
  [ "$IMAGE_TAG" != latest ] || die "the tag 'latest' says nothing about the code - use a commit"
  export IMAGE_TAG
  IMAGE="$REGISTRY:$IMAGE_TAG"
}

need() { command -v "$1" >/dev/null 2>&1 || die "$1 is not installed (${2:-})"; }

cmd_env() {
  load_settings
  cat <<EOF
image      $IMAGE
platform   $PLATFORM
cluster    $KUBE_CONTEXT
namespace  $NAMESPACE
release    $RELEASE
address    https://$HOST
secrets    $( [ -f "$secrets" ] && echo "deploy/prod.secrets.env (the chart makes the Secret)" || echo "the Secret sddwiki-secrets in the cluster")
EOF
}

cmd_build() {
  load_settings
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
  load_settings
  need docker
  docker image inspect "$IMAGE" >/dev/null 2>&1 || die "no local image $IMAGE - run: deploy/deploy.sh build"
  say "push $IMAGE"
  docker push "$IMAGE" || die "push failed - logged in? docker login ${REGISTRY%%/*}"
}

# helm arguments shared by deploy and template; the secrets file becomes a temporary values file (never on the
# command line, deleted on exit)
helm_args() {
  HELM_ARGS=(--namespace "$NAMESPACE" -f "$chart/values.yaml"
    --set-string "image.repository=$REGISTRY" --set-string "image.tag=$IMAGE_TAG" --set-string "ingress.host=$HOST")
  [ -f "$secrets" ] || return 0
  SECRET_VALUES="$(mktemp)"
  trap 'rm -f "$SECRET_VALUES"' EXIT
  ( unset DB_CONNECTION_STRING OWNER_PASSWORD; load_env_file "$secrets"
    [ -n "${DB_CONNECTION_STRING:-}" ] || die "$secrets: DB_CONNECTION_STRING is empty"
    yaml() { local s="${1//\\/\\\\}"; printf '"%s"' "${s//\"/\\\"}"; }
    umask 077
    printf 'secret:\n  existingSecret: ""\n  connectionString: %s\n  ownerPassword: %s\n' \
      "$(yaml "$DB_CONNECTION_STRING")" "$(yaml "${OWNER_PASSWORD:-}")" > "$SECRET_VALUES" ) || exit 1
  HELM_ARGS+=(-f "$SECRET_VALUES")
}

cmd_template() {
  load_settings
  need helm "https://helm.sh/docs/intro/install/"
  helm_args
  helm template "$RELEASE" "$chart" "${HELM_ARGS[@]}"
}

cmd_deploy() {
  load_settings
  need helm "https://helm.sh/docs/intro/install/"
  if [ -z "${YES:-}" ]; then
    [ -t 0 ] || die "deploying needs a terminal to confirm (or YES=1)"
    read -r -p "Deploy $IMAGE to $KUBE_CONTEXT/$NAMESPACE? [y/N] " answer
    [[ "$answer" =~ ^[yY] ]] || die "stopped"
  fi
  helm_args
  say "deploy $IMAGE to $KUBE_CONTEXT/$NAMESPACE (release $RELEASE)"
  helm upgrade --install "$RELEASE" "$chart" "${HELM_ARGS[@]}" \
    --kube-context "$KUBE_CONTEXT" --create-namespace --wait --timeout 10m --history-max 10
}

cmd_release() { cmd_build; cmd_push; cmd_deploy; }

cmd_status() {
  load_settings
  need helm
  helm status "$RELEASE" --namespace "$NAMESPACE" --kube-context "$KUBE_CONTEXT"
  helm history "$RELEASE" --namespace "$NAMESPACE" --kube-context "$KUBE_CONTEXT" --max 10
}

cmd_rollback() {
  load_settings
  need helm
  say "rollback $RELEASE in $KUBE_CONTEXT/$NAMESPACE${1:+ to revision $1}"
  helm rollback "$RELEASE" ${1:+"$1"} --namespace "$NAMESPACE" --kube-context "$KUBE_CONTEXT" --wait --timeout 10m
}

command="${1:-}"; shift || true
case "$command" in
  env) cmd_env ;;
  build) cmd_build ;;
  push) cmd_push ;;
  deploy) cmd_deploy ;;
  release) cmd_release ;;
  template) cmd_template ;;
  status) cmd_status ;;
  rollback) cmd_rollback "$@" ;;
  ""|-h|--help|help) usage ;;
  *) usage >&2; exit 2 ;;
esac
