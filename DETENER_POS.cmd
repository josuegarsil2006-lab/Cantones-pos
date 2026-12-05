@echo off
taskkill /im CantonesPOS.exe /f >nul 2>&1
echo Cantones POS detenido.
timeout /t 2 >nul
