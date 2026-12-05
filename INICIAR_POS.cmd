@echo off
set "BASE=C:\Users\josue\Downloads\cantones_mil_delicias_pos_app_escritorio (1)\cantones_mil_delicias_pos_app_escritorio\CantonesPOS_CSharp"
if exist "%~dp0salida_exe\CantonesPOS.exe" set "BASE=%~dp0"
cd /d "%BASE%\salida_exe" 2>nul
if not exist CantonesPOS.exe (echo No encuentro salida_exe\CantonesPOS.exe. Ejecuta CREAR_EXE.cmd primero & pause & exit /b)
tasklist /fi "imagename eq CantonesPOS.exe" | find /i "CantonesPOS.exe" >nul
if errorlevel 1 (
  powershell -NoProfile -WindowStyle Hidden -Command "Start-Process -FilePath '.\CantonesPOS.exe' -WindowStyle Hidden"
  timeout /t 4 /nobreak >nul
)
rem Ventana propia, como una aplicacion (sin pestanas ni barra de direcciones)
start "" msedge --app=http://localhost:5080 --window-size=1366,800
if errorlevel 1 start "" chrome --app=http://localhost:5080
