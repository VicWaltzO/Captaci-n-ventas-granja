@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Instalar-VentasGranja.ps1"
if errorlevel 1 (
    echo.
    echo No se pudo completar la instalacion.
    pause
    exit /b 1
)
