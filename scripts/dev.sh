#!/usr/bin/env bash
# Local development without the app container: database in docker, migrations, then the Api with dotnet run.
# Front: in a second terminal `cd web && yarn dev` (http://localhost:5173, /api goes to the Api on 5180).
set -euo pipefail
cd "$(dirname "$0")/.."

docker compose up -d --wait db
dotnet run --project src/SddWiki.Migrator
dotnet run --project src/SddWiki.Api
