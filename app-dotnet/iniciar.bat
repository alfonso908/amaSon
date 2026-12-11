@echo off
rem ============================================================
rem  amaSon - Arranca la API y abre la app en Windows (para probar)
rem  Uso: doble clic en este archivo.
rem ============================================================
title amaSon - Lanzador
cd /d "%~dp0"

rem 1. Arrancar la API en otra ventana (si no estaba ya arrancada)
curl.exe -s -o nul http://localhost:5164/openapi/v1.json
if %errorlevel%==0 (
    echo La API ya estaba arrancada.
) else (
    echo Arrancando la API en otra ventana...
    start "amaSon API" cmd /k dotnet run --project src\AmaSonApi --launch-profile http
)

rem 2. Esperar a que la API responda (maximo 2 minutos)
echo Esperando a que la API responda...
set /a intentos=0
:esperar
curl.exe -s -o nul http://localhost:5164/openapi/v1.json
if %errorlevel%==0 goto api_lista
set /a intentos+=1
if %intentos% geq 60 (
    echo.
    echo ERROR: la API no responde. Mira la ventana "amaSon API" para ver el error.
    pause
    exit /b 1
)
timeout /t 2 /nobreak >nul
goto esperar

:api_lista
echo API lista en http://localhost:5164

rem 3. Compilar y abrir la app (version Windows, solo para probar)
echo Abriendo la app (la primera vez tarda un poco en compilar)...
dotnet run --project src\AmaSonReparto -p:EnWindows=true
if errorlevel 1 (
    echo.
    echo ERROR: no se pudo abrir la app. Revisa los mensajes de arriba.
    pause
)
