#!/usr/bin/env bash
# A clean SDD Wiki for the end-to-end tests: a separate docker compose project (sddwiki-e2e) with its own database and
# S3, built from the working tree, with the demo content. The development stack (sddwiki, :8080) is not touched.
#   e2e/stack.sh        start over: remove the old e2e stack and its data, build, migrate, add the demo content
#   e2e/stack.sh down   remove the e2e stack and its data
set -euo pipefail
cd "$(dirname "$0")/../.."

export COMPOSE_PROJECT_NAME=sddwiki-e2e
export APP_PORT=${E2E_APP_PORT:-8090} DB_PORT=${E2E_DB_PORT:-5434} S3_PORT=${E2E_S3_PORT:-9110} S3_CONSOLE_PORT=${E2E_S3_CONSOLE_PORT:-9111}

docker compose down -v --remove-orphans
[ "${1:-}" = down ] && exit 0

docker compose up -d --build --wait db migrate app s3
# the Migrator as Development for this one run, so the demo seed is allowed (the app stays Production)
docker compose run --rm -e DOTNET_ENVIRONMENT=Development migrate --seed-demo
echo "E2E stack ready: http://localhost:$APP_PORT (owner / wiki123). Run: yarn e2e"
