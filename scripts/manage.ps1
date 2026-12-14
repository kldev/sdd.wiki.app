# Manages SDD Wiki locally: docker compose, the Migrator, seeds, the Api and the front.
# Usage: .\scripts\manage.ps1            menu, asks what to do
#        .\scripts\manage.ps1 <action>   runs one action, e.g. .\scripts\manage.ps1 seed-demo (list: .\scripts\manage.ps1 help)
param([string]$Action)

Set-Location (Join-Path $PSScriptRoot '..')
$AppPort = if ($env:APP_PORT) { $env:APP_PORT } else { '8080' }
$AppUrl = "http://localhost:$AppPort"

function Write-Step([string]$Text) { Write-Host "`n> $Text" -ForegroundColor Blue }

# runs a native command and throws when it fails, so an action stops at the first error
function Invoke-Native([string]$What, [scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw $What }
}

function Start-Database {
    Write-Step 'Database (docker compose, port 5433)'
    Invoke-Native 'The database did not start - is Docker running?' { docker compose up -d --wait db }
}

# The Migrator with dotnet run, or - without the .NET SDK, or with MIGRATOR_IN_DOCKER=1 - in the migrate container.
# The container runs it as Development only for this one run, so the seeds are allowed; the app stays Production.
function Invoke-Migrator([string[]]$Arguments = @()) {
    Start-Database
    if ($env:MIGRATOR_IN_DOCKER -ne '1' -and (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Write-Step "Migrator $($Arguments -join ' ')"
        Invoke-Native 'The Migrator failed.' { dotnet run --project src/SddWiki.Migrator -- @Arguments }
    }
    else {
        Write-Step "Migrator $($Arguments -join ' ') (in the migrate container, no local .NET needed)"
        Invoke-Native 'The Migrator failed.' { docker compose run --build --rm -e DOTNET_ENVIRONMENT=Development migrate @Arguments }
    }
}

# Asks whether to add the demo content; only when someone answers (a console), never when the input is redirected.
function Request-Demo {
    if ([Console]::IsInputRedirected) { return }
    $answer = Read-Host 'Add the demo content (accounts, spaces IT and PRJ, pages, specs)? [y/N]'
    if ($answer -match '^[yY]') { Invoke-Migrator @('--seed-demo') }
    else { Write-Host 'Later: .\manage.ps1 seed-demo' }
}

function Start-DockerAll {
    Write-Step 'Everything in Docker: image, migrations, app'
    Invoke-Native 'The image did not build.' { docker compose build }
    Start-Database
    Invoke-Native 'Migrations failed.' { docker compose run --rm migrate }
    Invoke-Native 'The app did not start.' { docker compose up -d --wait app }
    Write-Host "SDD Wiki is running on $AppUrl (owner / wiki123 unless set in .env)"
    Request-Demo
}

function Start-Api {
    Invoke-Migrator
    Write-Step 'Api on http://localhost:5180 (Ctrl+C stops it)'
    dotnet run --project src/SddWiki.Api
}

function Start-Front {
    Write-Step 'Front on http://localhost:5173 (Ctrl+C stops it; the Api must run on 5180)'
    Push-Location web
    try { yarn dev } finally { Pop-Location }
}

function Show-Status {
    Write-Step 'Containers'
    docker compose ps
    Write-Step 'Ports'
    foreach ($port in @(@(5433, 'database'), @(5180, 'api'), @(5173, 'front'), @([int]$AppPort, 'docker-app'))) {
        $up = Get-NetTCPConnection -LocalPort $port[0] -State Listen -ErrorAction SilentlyContinue
        '  {0,-6} {1,-11} {2}' -f $port[0], $port[1], $(if ($up) { 'up' } else { '-' })
    }
}

function Show-Logs { docker compose logs --tail 100 -f app }

function Stop-Containers {
    Write-Step 'Stopping the containers (data is kept)'
    Invoke-Native 'docker compose stop failed.' { docker compose stop }
}

function Reset-Everything {
    $answer = Read-Host 'This deletes the containers and ALL local data (database, keys). Type "yes" to go on'
    if ($answer -ne 'yes') { Write-Host 'Nothing deleted.'; return }
    Write-Step 'Deleting containers and volumes'
    Invoke-Native 'docker compose down failed.' { docker compose down -v }
    Invoke-Migrator
    Request-Demo
}

function Invoke-Tests {
    Write-Step 'Tests: domain, API (Testcontainers, needs Docker), front type check and lint'
    Invoke-Native 'Domain tests failed.' { dotnet test --project tests/SddWiki.Domain.Tests }
    Invoke-Native 'API tests failed.' { dotnet test --project tests/SddWiki.Api.Tests }
    Push-Location web
    try {
        Invoke-Native 'Type check failed.' { yarn tsc -b }
        Invoke-Native 'Lint failed.' { yarn lint }
    }
    finally { Pop-Location }
}

$Actions = [ordered]@{
    'docker'    = @("Start everything in Docker (build, migrations, app on $AppUrl)", { Start-DockerAll })
    'api'       = @('Development: database in Docker, migrations, Api with dotnet run on :5180', { Start-Api })
    'front'     = @('Development: front with Vite on :5173', { Start-Front })
    'migrate'   = @('Apply database migrations', { Invoke-Migrator })
    'seed'      = @('Add the development accounts (pnair, tsilva, lfischer, sokafor - password wiki123)', { Invoke-Migrator @('--seed') })
    'seed-demo' = @('Add the demo content: accounts, spaces IT and PRJ, pages and specs', { Invoke-Migrator @('--seed-demo') })
    'status'    = @('Show containers and which ports answer', { Show-Status })
    'logs'      = @('Follow the logs of the app container', { Show-Logs })
    'stop'      = @('Stop the containers (data is kept)', { Stop-Containers })
    'reset'     = @('Start over: delete containers and all data', { Reset-Everything })
    'test'      = @('Run the tests', { Invoke-Tests })
}

function Show-Usage {
    Write-Host 'Actions:'
    foreach ($key in $Actions.Keys) { '  {0,-10} {1}' -f $key, $Actions[$key][0] }
}

# the action writes straight to the console (not captured, so dotnet, yarn and docker keep their colours and live output)
function Invoke-Action([string]$Key) {
    $script:Failed = $false
    try { & $Actions[$Key][1] }
    catch { Write-Host $_.Exception.Message -ForegroundColor Red; $script:Failed = $true }
}

if ($Action) {
    if ($Action -in 'help', '-h', '--help') { Show-Usage; exit 0 }
    if (-not $Actions.Contains($Action)) { Write-Host "Unknown action: $Action"; Show-Usage; exit 2 }
    Invoke-Action $Action
    if ($script:Failed) { exit 1 } else { exit 0 }
}

$keys = @($Actions.Keys)
while ($true) {
    Write-Host "`nSDD Wiki - what do you want to do?" -ForegroundColor White
    for ($i = 0; $i -lt $keys.Count; $i++) { '  {0,2}) {1}' -f ($i + 1), $Actions[$keys[$i]][0] }
    '   0) Exit'
    $choice = Read-Host '>'
    if (-not $choice -or $choice -eq '0') { exit 0 }
    $number = 0
    if ([int]::TryParse($choice, [ref]$number) -and $number -ge 1 -and $number -le $keys.Count) {
        Invoke-Action $keys[$number - 1]
        if ($script:Failed) { Write-Host 'Done with errors.' }
    }
    else { Write-Host 'Pick a number from the list.' }
}
