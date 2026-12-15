@echo off
setlocal
title amaSon - Datos de prueba
cd /d "%~dp0"

set "Datos__Temporales=true"
set "ASPNETCORE_ENVIRONMENT=Development"
set "AMASON_API_LOCAL=http://localhost:5165/"
set "COMPROBAR_API=curl.exe --silent --fail --max-time 2 --output nul %AMASON_API_LOCAL%openapi/v1.json"

%COMPROBAR_API%
if not errorlevel 1 (
    echo El puerto 5165 ya responde. Cierra la ventana "amaSon API local" y vuelve a abrir este archivo.
    pause
    exit /b 1
)

start "amaSon API local" /min cmd /k dotnet run --project src\AmaSonApi --no-launch-profile -- --urls http://localhost:5165

for /l %%i in (1,1,60) do (
    %COMPROBAR_API%
    if not errorlevel 1 goto abrir_app
    timeout /t 2 /nobreak >nul
)

echo La API local no responde. Revisa la ventana "amaSon API local".
pause
exit /b 1

:abrir_app
echo Abriendo amaSon con datos de prueba...
dotnet run --project src\AmaSonReparto -p:EnWindows=true
if errorlevel 1 (
    echo No se pudo abrir la app. Revisa los mensajes de arriba.
    pause
    exit /b 1
)
