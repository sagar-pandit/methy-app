#!/usr/bin/env pwsh
# scripts/seed-db.ps1
# Purpose : Loads the sample restaurants and menus into the Catalog database.
# Usage   : ./scripts/seed-db.ps1
#           Safe to run again: only missing rows are added.
# Requires: Docker. SQL Server is started and the migrations applied first, if needed.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-Step([string]$Message) {
  Write-Host "`n==> $Message" -ForegroundColor Cyan
}

Write-Step 'Loading the sample data'

# Native commands do not stop the script on failure, so check the exit code.
docker compose --project-directory "$PSScriptRoot/../infra/docker" run --rm catalog-seed
if ($LASTEXITCODE -ne 0) { throw 'Loading the sample data failed.' }

Write-Host "`n[DONE] Sample data loaded." -ForegroundColor Green
