#!/usr/bin/env pwsh
# scripts/reset.ps1
# Purpose : Tears down and re-initialises the local development environment.
#           Stops containers, removes volumes, recreates the database and queues, re-seeds data.
# Usage   : ./scripts/reset.ps1 [-SkipSeed]
# WARNING : This destroys all local database data. Do not run against production.

param(
  [switch]$SkipSeed
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-Step([string]$Message) {
  Write-Host "`n==> $Message" -ForegroundColor Cyan
}

# Native commands do not stop the script on failure, so check the exit code.
function Invoke-Compose {
  docker compose --project-directory "$PSScriptRoot/../infra/docker" @args
  if ($LASTEXITCODE -ne 0) { throw "docker compose $args failed." }
}

# ─── Confirm intent ────────────────────────────────────────────────────────
Write-Host '[WARNING] This will delete all local database volumes and data.' -ForegroundColor Yellow
$confirm = Read-Host 'Type YES to continue'
if ($confirm -ne 'YES') {
  Write-Host 'Reset cancelled.' -ForegroundColor Gray
  exit 0
}

# ─── Stop containers and remove volumes ────────────────────────────────────
Write-Step 'Stopping Docker Compose services and removing volumes'
Invoke-Compose down --volumes --remove-orphans

# ─── Restart and initialise ────────────────────────────────────────────────
# Each init container waits for its server to be healthy before it runs.
Write-Step 'Starting SQL Server and creating the database'
Invoke-Compose run --rm sql-init

Write-Step 'Starting RabbitMQ and importing its definitions'
Invoke-Compose run --rm rabbitmq-init

# ─── Seed (optional) ───────────────────────────────────────────────────────
if (-not $SkipSeed) {
  Write-Step 'Seeding database'
  & "$PSScriptRoot/seed-db.ps1"
}

Write-Host "`n[DONE] Environment reset complete." -ForegroundColor Green
