@echo off
rem ============================================================
rem  amaSon - Modo desarrollador (solo en este PC)
rem  Abre la API y la app en Windows y las actualiza solas cada vez
rem  que guardas un cambio en src. No usa Render.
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
echo OJO: los datos son los de la conexion de tus user-secrets. Si es la del instituto, son datos reales.
echo.
set "ArtifactsPath=%SALIDA%\app"
set "EnWindows=true"
dotnet watch --non-interactive --no-hot-reload --project src\AmaSonReparto run
echo.
echo La app se ha detenido. Cierra tambien la ventana "amaSon API dev".
pause
