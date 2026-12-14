#!/usr/bin/env bash
# Shortcut to scripts/manage.sh: the menu for Docker, the Api, the front, migrations, seeds and tests.
# Usage: ./manage.sh [action]   (./manage.sh help lists the actions)
exec "$(dirname "$0")/scripts/manage.sh" "$@"
