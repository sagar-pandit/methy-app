#!/usr/bin/env pwsh
#requires -Version 7
# scripts/setup-sign-in.ps1
# Purpose : Prepares what sign-in needs on this machine: the HTTPS certificate and the local secrets.
# Usage   : ./scripts/setup-sign-in.ps1
#           Safe to run again. A secret that is already set is never changed.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$dockerDir = Join-Path $PSScriptRoot '../infra/docker'
$certDir = Join-Path $dockerDir 'certs'
$envFile = Join-Path $dockerDir '.env'
$secretNames = @(
  'KEYCLOAK_ADMIN_PASSWORD'
  'KEYCLOAK_DB_PASSWORD'
  'GATEWAY_CLIENT_SECRET'
  'SESSION_REDIS_PASSWORD'
  'SAMPLE_USER_PASSWORD'
)

function Write-Step([string]$Message) {
  Write-Host "`n==> $Message" -ForegroundColor Cyan
}

function Invoke-DevCerts {
  dotnet dev-certs https @args
  if ($LASTEXITCODE -ne 0) { throw "dotnet dev-certs https $args failed." }
}

# Trusting asks you to confirm, so a CI runner, where no one can, only creates the certificate.
function Initialize-Certificate {
  if ($env:CI) { return }

  dotnet dev-certs https --check --trust | Out-Null
  if ($LASTEXITCODE -ne 0) { Invoke-DevCerts --trust }
}

# The same two files serve the gateway, Keycloak and the Angular dev server.
function Export-Certificate {
  New-Item -ItemType Directory -Force $certDir | Out-Null
  Invoke-DevCerts --export-path (Join-Path $certDir 'localhost.pem') --format PEM --no-password

  # The containers run as their own users, so on Linux the files must be readable by all.
  if (-not $IsWindows) { chmod 644 "$certDir/localhost.pem" "$certDir/localhost.key" }
}

function Get-RandomCharacter([string]$Set) {
  $Set[[System.Security.Cryptography.RandomNumberGenerator]::GetInt32($Set.Length)]
}

# Upper case, lower case, a digit and a symbol, as SQL Server asks, then 20 more characters.
# No character here needs quoting in .env, SQL, a shell or a connection string.
function New-Secret {
  $sets = 'ABCDEFGHJKLMNPQRSTUVWXYZ', 'abcdefghijkmnpqrstuvwxyz', '23456789'
  $first = $sets | ForEach-Object { Get-RandomCharacter $_ }
  $rest = 1..20 | ForEach-Object { Get-RandomCharacter (-join $sets) }
  -join (@($first) + '-' + @($rest))
}

function Set-MissingSecrets {
  $lines = [System.Collections.Generic.List[string]]::new()
  if (Test-Path $envFile) { $lines.AddRange([string[]]@(Get-Content $envFile)) }

  foreach ($name in $secretNames) {
    if ($lines -match "^\s*$name=\s*\S") { continue }

    $empty = $lines.FindIndex({ param($line) $line -match "^\s*$name=" })
    $entry = "$name=$(New-Secret)"
    if ($empty -ge 0) { $lines[$empty] = $entry } else { $lines.Add($entry) }
    Write-Host "  [SET] $name"
  }

  Set-Content -Path $envFile -Value $lines -Encoding utf8NoBOM
}

Write-Step 'Preparing the HTTPS certificate'
Initialize-Certificate
Export-Certificate

Write-Step 'Writing missing secrets to infra/docker/.env'
Set-MissingSecrets

Write-Host "`n[DONE] Sign-in is ready to start." -ForegroundColor Green
