@echo off
rem ============================================================
rem  amaSon - Abre la app en Windows (para probar) con la API de Render
rem  Uso: doble clic en este archivo. No arranca la API en este PC:
rem  para eso esta iniciar-local.bat.
rem ============================================================
title amaSon - Lanzador
cd /d "%~dp0"

rem 1. Despertar la API de Render (si lleva un rato sin uso, tarda hasta un minuto)
echo Conectando con la API de Render...
curl.exe --silent --fail --max-time 90 --output nul https://amason-api.onrender.com/salud
if errorlevel 1 echo AVISO: la API de Render no responde. Revisa tu conexion a Internet o el panel de Render.

rem 2. Compilar y abrir la app (version Windows, solo para probar)
echo Abriendo la app (la primera vez tarda un poco en compilar)...
dotnet run --project src\AmaSonReparto -p:EnWindows=true
if errorlevel 1 (
    echo.
    echo ERROR: no se pudo abrir la app. Revisa los mensajes de arriba.
    pause
)
