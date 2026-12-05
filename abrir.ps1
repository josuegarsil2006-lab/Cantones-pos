# abrir.ps1 — Cierra el servidor viejo, compila la versión nueva y la abre.
# Usa .NET 8 si está instalado; si solo hay .NET 10, compila igual con .NET 10.
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
Get-Process CantonesPOS -ErrorAction SilentlyContinue | Stop-Process -Force
# El servidor viejo puede estar corriendo como "dotnet": se cierra lo que esté usando el puerto 5080.
Get-NetTCPConnection -LocalPort 5080 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
Start-Sleep -Seconds 1
$env:NUGET_PACKAGES = "$PSScriptRoot\paquetes"
$env:DOTNET_ROLL_FORWARD = "Major"
$sdks = (dotnet --list-sdks) -join "`n"
$marco = if ($sdks -match "(?m)^8\.") { "net8.0" } else { "net10.0" }
$env:CANTONES_TFM = $marco
Write-Host "Compilando para $marco ..." -ForegroundColor Yellow
dotnet build src/Cantones.Api -c Release -p:TreatWarningsAsErrors=false
if ($LASTEXITCODE -ne 0) { Write-Host "No compiló. Mandá captura de los errores en rojo." -ForegroundColor Red; Read-Host "Enter para salir"; exit 1 }
Write-Host "Listo. Abrí http://localhost:5080 en Chrome (Ctrl + F5)." -ForegroundColor Green
Start-Process "http://localhost:5080"
dotnet run --project src/Cantones.Api -c Release --no-build
