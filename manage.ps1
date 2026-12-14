# Shortcut to scripts\manage.ps1: the menu for Docker, the Api, the front, migrations, seeds and tests.
# Usage: .\manage.ps1 [action]   (.\manage.ps1 help lists the actions)
param([string]$Action)
& (Join-Path $PSScriptRoot 'scripts\manage.ps1') $Action
exit $LASTEXITCODE
