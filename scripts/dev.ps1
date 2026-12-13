# Local development without the app container: database in docker, migrations, then the Api with dotnet run.
# Front: in a second terminal `cd web; yarn dev` (http://localhost:5173, /api goes to the Api on 5180).
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

docker compose up -d --wait db
if ($LASTEXITCODE -ne 0) { throw 'The database did not start.' }
dotnet run --project src/SddWiki.Migrator
if ($LASTEXITCODE -ne 0) { throw 'Migrations failed.' }
dotnet run --project src/SddWiki.Api
