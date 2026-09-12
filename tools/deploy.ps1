# Deploy focus.nvm to GitHub Pages in one step.
# Bumps the service-worker cache version (so installed copies fetch the update), commits everything, pushes.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1 "what changed"
param([string]$Message = "Update focus.nvm")
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$sw = Join-Path $root 'sw.js'
$text = [IO.File]::ReadAllText($sw)
if ($text -match "const VERSION = 'focus-nvm-v(\d+)';") {
  $next = [int]$Matches[1] + 1
  $text = $text -replace "const VERSION = 'focus-nvm-v\d+';", "const VERSION = 'focus-nvm-v$next';"
  [IO.File]::WriteAllText($sw, $text, (New-Object Text.UTF8Encoding($false)))
  Write-Host "sw.js cache version -> focus-nvm-v$next"
} else {
  throw "Could not find the VERSION line in sw.js"
}

git add -A
git commit -m "$Message" -m "Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>" | Out-Host
git push origin main | Out-Host
Write-Host "Pushed. GitHub Pages usually goes live within a minute or two at https://nvmnjm.github.io/focus-nvm/"
