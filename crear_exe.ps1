# crear_exe.ps1 — Genera CantonesPOS.exe (un solo archivo, no necesita instalar .NET) en la carpeta "salida_exe".
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$env:NUGET_PACKAGES = "$PSScriptRoot\paquetes"
$sdks = (dotnet --list-sdks) -join "`n"
$env:CANTONES_TFM = if ($sdks -match "(?m)^8\.") { "net8.0" } else { "net10.0" }
dotnet publish src/Cantones.Api -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o salida_exe
if ($LASTEXITCODE -ne 0) { Write-Host "No se pudo crear el .exe. Mandá captura de los errores en rojo." -ForegroundColor Red; Read-Host "Enter"; exit 1 }
Write-Host "Listo: salida_exe\CantonesPOS.exe (doble clic y abrí http://localhost:5080)" -ForegroundColor Green
