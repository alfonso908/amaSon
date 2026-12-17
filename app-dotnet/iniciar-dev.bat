@echo off
rem ============================================================
rem  amaSon - Modo desarrollador (solo en este PC)
rem  Abre la API y la app en Windows y las actualiza solas cada vez
rem  que guardas un cambio en src.
rem  Sin la conexion a MySQL guardada (README, seccion 4) no hay API
rem  local: abre solo la app, con la API de Render.
rem  Para terminar: cierra esta ventana y la de "amaSon API dev".
rem ============================================================
setlocal
title amaSon - Desarrollo
cd /d "%~dp0"

set "ASPNETCORE_ENVIRONMENT=Development"
set "AMASON_API_LOCAL=http://localhost:5165/"
set "COMPROBAR_API=curl.exe --silent --fail --max-time 2 --output nul %AMASON_API_LOCAL%salud"
set "DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER=1"
set "SALIDA=%TEMP%\amaSon-dev"

rem Sin conexion a MySQL la API no arranca. Aqui solo se mira si existe, sin mostrarla
if defined ConnectionStrings__AmaSonLectura goto api_local
dotnet user-secrets list --project src\AmaSonApi 2>nul | findstr /r /c:"^ConnectionStrings:AmaSonLectura = ." >nul
if not errorlevel 1 goto api_local

echo.
echo No hay conexion a MySQL guardada en este PC: se usa la API de Render.
echo Los cambios de la app se ven al guardar. Los de la API no: para eso, guarda la conexion (README, seccion 4).
echo Conectando con Render (puede tardar un minuto)...
set "AMASON_API_LOCAL="
curl.exe --silent --fail --max-time 90 --output nul https://amason-api.onrender.com/salud
if errorlevel 1 echo AVISO: la API de Render no responde. Revisa tu conexion a Internet o el panel de Render.
goto abrir_app

:api_local
%COMPROBAR_API%
if not errorlevel 1 (
    echo El puerto 5165 ya responde. Cierra la ventana de la API local y vuelve a abrir este archivo.
    pause
    exit /b 1
)

rem Una clave para toda la sesion: asi no hay que volver a entrar cuando la API se reinicia
for /f %%k in ('powershell -NoProfile -Command "[guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')"') do set "Jwt__Key=%%k"

rem Cada una compila en su carpeta: las dos se actualizan a la vez sin pisarse
echo Arrancando la API (la primera vez tarda un poco en compilar)...
set "ArtifactsPath=%SALIDA%\api"
start "amaSon API dev" /min cmd /k dotnet watch --non-interactive --no-hot-reload --project src\AmaSonApi run --no-launch-profile -- --urls http://localhost:5165

for /l %%i in (1,1,90) do (
    %COMPROBAR_API%
    if not errorlevel 1 goto abrir_app
    "%SystemRoot%\System32\timeout.exe" /t 2 /nobreak >nul
)
echo La API no responde. Revisa la ventana "amaSon API dev".
pause
exit /b 1

:abrir_app
echo.
echo Abriendo la app. Deja esta ventana abierta: al guardar un cambio, la app se cierra y se abre actualizada.
echo OJO: con la API de Render o la base del instituto, los datos son reales.
echo.
set "ArtifactsPath=%SALIDA%\app"
set "EnWindows=true"
dotnet watch --non-interactive --no-hot-reload --project src\AmaSonReparto run
echo.
echo La app se ha detenido. Si esta abierta la ventana "amaSon API dev", cierrala tambien.
pause
