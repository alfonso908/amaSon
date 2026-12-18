@echo off
setlocal
title amaSon - API web
cd /d "%~dp0"

dotnet run --project backend/AmaSon.Api --launch-profile http --disable-build-servers --artifacts-path "%~dp0obj\web-local"
if errorlevel 1 (
    echo.
    echo No se pudo ejecutar la API web. Revisa el error de arriba.
    pause
    exit /b 1
)
