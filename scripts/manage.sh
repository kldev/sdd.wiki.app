#!/usr/bin/env bash
# Manages SDD Wiki locally: docker compose, the Migrator, seeds, the Api and the front.
# Usage: scripts/manage.sh            menu, asks what to do
#        scripts/manage.sh <action>   runs one action, e.g. scripts/manage.sh seed-demo (list: scripts/manage.sh help)
set -uo pipefail
cd "$(dirname "$0")/.."

APP_URL="http://localhost:${APP_PORT:-8080}"

step() { printf '\n\033[1;34m> %s\033[0m\n' "$*"; }
fail() { printf '\033[1;31m%s\033[0m\n' "$*"; return 1; }

db_up() {
    step "Database (docker compose, port 5433)"
    docker compose up -d --wait db || fail "The database did not start - is Docker running?"
}

# The Migrator with dotnet run, or - without the .NET SDK, or with MIGRATOR_IN_DOCKER=1 - in the migrate container.
# The container runs it as Development only for this one run, so the seeds are allowed; the app stays Production.
migrator() { # extra arguments go to the Migrator, e.g. --seed-demo
    db_up || return 1
    if [ "${MIGRATOR_IN_DOCKER:-0}" != 1 ] && command -v dotnet >/dev/null 2>&1; then
        step "Migrator $*"
        dotnet run --project src/SddWiki.Migrator -- "$@" || fail "The Migrator failed."
    else
        step "Migrator $* (in the migrate container, no local .NET needed)"
        docker compose run --build --rm -e DOTNET_ENVIRONMENT=Development migrate "$@" || fail "The Migrator failed."
    fi
}

# Asks whether to add the demo content; only when someone answers (a terminal), never in a script.
offer_demo() {
    [ -t 0 ] || return 0
    printf 'Add the demo content (accounts, spaces IT and PRJ, pages, specs)? [y/N] '
    read -r answer
    case "$answer" in [yY]*) migrator --seed-demo ;; *) echo "Later: ./manage.sh seed-demo" ;; esac
}

docker_all() {
    step "Everything in Docker: image, migrations, app"
    docker compose build || return 1
    db_up || return 1
    docker compose run --rm migrate || return 1
    docker compose up -d --wait app || return 1
    echo "SDD Wiki is running on $APP_URL (owner / wiki123 unless set in .env)"
    offer_demo
}

api() {
    migrator || return 1
    step "Api on http://localhost:5180 (Ctrl+C stops it)"
    dotnet run --project src/SddWiki.Api
}

front() {
    step "Front on http://localhost:5173 (Ctrl+C stops it; the Api must run on 5180)"
    (cd web && yarn dev)
}

status() {
    step "Containers"
    docker compose ps
    step "Ports"
    for port in 5433:database 5180:api 5173:front "${APP_PORT:-8080}:docker-app"; do
        if (exec 3<>"/dev/tcp/127.0.0.1/${port%%:*}") 2>/dev/null; then state=up; else state=-; fi
        printf '  %-6s %-11s %s\n' "${port%%:*}" "${port#*:}" "$state"
    done
}

logs() { docker compose logs --tail 100 -f app; }

stop() {
    step "Stopping the containers (data is kept)"
    docker compose stop
}

reset() {
    printf 'This deletes the containers and ALL local data (database, keys). Type "yes" to go on: '
    read -r answer
    [ "$answer" = "yes" ] || { echo "Nothing deleted."; return 0; }
    step "Deleting containers and volumes"
    docker compose down -v || return 1
    migrator || return 1
    offer_demo
}

tests() {
    step "Tests: domain, API (Testcontainers, needs Docker), front type check and lint"
    dotnet test --project tests/SddWiki.Domain.Tests || return 1
    dotnet test --project tests/SddWiki.Api.Tests || return 1
    (cd web && yarn tsc -b && yarn lint)
}

ACTIONS=(
    "docker|Start everything in Docker (build, migrations, app on $APP_URL)"
    "api|Development: database in Docker, migrations, Api with dotnet run on :5180"
    "front|Development: front with Vite on :5173"
    "migrate|Apply database migrations"
    "seed|Add the development accounts (pnair, tsilva, lfischer, sokafor - password wiki123)"
    "seed-demo|Add the demo content: accounts, spaces IT and PRJ, pages and specs"
    "status|Show containers and which ports answer"
    "logs|Follow the logs of the app container"
    "stop|Stop the containers (data is kept)"
    "reset|Start over: delete containers and all data"
    "test|Run the tests"
)

run() {
    case "$1" in
        docker) docker_all ;;
        api) api ;;
        front) front ;;
        migrate) migrator ;;
        seed) migrator --seed ;;
        seed-demo) migrator --seed-demo ;;
        status) status ;;
        logs) logs ;;
        stop) stop ;;
        reset) reset ;;
        test) tests ;;
        *) return 2 ;;
    esac
}

usage() {
    echo "Actions:"
    for entry in "${ACTIONS[@]}"; do printf '  %-10s %s\n' "${entry%%|*}" "${entry#*|}"; done
}

if [ $# -gt 0 ]; then
    if [ "$1" = help ] || [ "$1" = -h ] || [ "$1" = --help ]; then usage; exit 0; fi
    run "$1"
    code=$?
    [ $code -eq 2 ] && { echo "Unknown action: $1"; usage; }
    exit $code
fi

while true; do
    printf '\n\033[1mSDD Wiki - what do you want to do?\033[0m\n'
    i=1
    for entry in "${ACTIONS[@]}"; do printf '  %2d) %s\n' "$i" "${entry#*|}"; i=$((i + 1)); done
    printf '   0) Exit\n> '
    read -r choice || exit 0
    [ "$choice" = 0 ] || [ -z "$choice" ] && exit 0
    if [[ "$choice" =~ ^[0-9]+$ ]] && [ "$choice" -le "${#ACTIONS[@]}" ]; then
        entry="${ACTIONS[$((choice - 1))]}"
        run "${entry%%|*}" || echo "Done with errors."
    else
        echo "Pick a number from the list."
    fi
done
