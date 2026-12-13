# Installs or updates SDD Wiki with docker compose: build the image, run the Migrator, start the app.
# Usage: .\scripts\install.ps1   (PowerShell 7 or Windows PowerShell 5.1, from any folder)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

function Invoke-Step([string] $title, [scriptblock] $command) {
    Write-Host $title
    & $command
    if ($LASTEXITCODE -ne 0) { throw "Failed: $title (exit code $LASTEXITCODE)" }
}

Invoke-Step '1/3 Building the image' { docker compose build }
Invoke-Step '2/3 Starting the database' { docker compose up -d --wait db }
Invoke-Step '2/3 Applying database migrations (Migrator)' { docker compose run --rm migrate }
Invoke-Step '3/3 Starting the app' { docker compose up -d --wait app }

$port = if ($env:APP_PORT) { $env:APP_PORT } else { '8080' }
Write-Host "SDD Wiki is running on http://localhost:$port"
