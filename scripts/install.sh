#!/usr/bin/env bash
# Installs or updates SDD Wiki with docker compose: build the image, run the Migrator, start the app.
# Usage: scripts/install.sh   (from any folder)
set -euo pipefail
cd "$(dirname "$0")/.."

echo "1/3 Building the image"
docker compose build

echo "2/3 Applying database migrations (Migrator)"
docker compose up -d --wait db
docker compose run --rm migrate

echo "3/3 Starting the app"
docker compose up -d --wait app

echo "SDD Wiki is running on http://localhost:${APP_PORT:-8080}"
