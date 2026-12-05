# empezar_base_nueva.ps1 — Guarda la base de este sistema (NO la borra) y deja que arranque una nueva y vacía.
# Después: abrí el sistema con abrir.ps1, creá los usuarios y traé el historial (Red e impresora > Traer historial) ANTES de vender.
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
Get-NetTCPConnection -LocalPort 5080 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
Start-Sleep -Seconds 1
$datos = Join-Path $PSScriptRoot "src\Cantones.Api\datos"
$guardar = Join-Path $datos ("base_anterior_" + (Get-Date -Format "yyyyMMdd-HHmmss"))
New-Item -ItemType Directory -Force -Path $guardar | Out-Null
Get-ChildItem $datos -Filter "cantones.db*" -File | Move-Item -Destination $guardar
Write-Host "Listo. La base vieja quedó guardada en: $guardar" -ForegroundColor Green
Write-Host "Ahora corré abrir.ps1, creá los usuarios y traé el historial." -ForegroundColor Yellow
