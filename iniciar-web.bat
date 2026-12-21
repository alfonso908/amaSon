@echo off
setlocal EnableExtensions DisableDelayedExpansion
title amaSon - Web
pushd "%~dp0" || exit /b 1

set "modo=--local"
set "puerto_api=5065"
set "cabecera_api=X-AmaSon-Local"
set "valor_api=mysql"
set "opciones_angular="
if /i "%~1"=="--remoto" (
    set "modo=--remoto"
    set "puerto_api=5067"
    set "cabecera_api=X-AmaSon-Remoto"
    set "valor_api=mysql"
    set "opciones_angular=--port 4201 --proxy-config proxy-remoto.conf.json"
    shift
)

node.exe -e "process.exit(Number(process.versions.node.split('.')[0]) < 22 ? 1 : 0)" >nul 2>&1
if errorlevel 1 (
    echo Instala Node.js 22 o superior para ejecutar Angular.
    goto error
)

where.exe npm.cmd >nul 2>&1
if errorlevel 1 (
    echo No encuentro npm.cmd en el PATH. Comprueba la instalacion de Node.js.
    goto error
)

if not exist "frontend\node_modules\.bin\ng.cmd" (
    echo Instalando las dependencias del frontend...
    call npm.cmd ci --prefix frontend
    if errorlevel 1 goto error
)

call :esperar_api 0
if errorlevel 2 goto api_incorrecta

if "%modo%"=="--local" (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File iniciar-mysql-local.ps1
    if errorlevel 1 goto error
)

call :esperar_api 0
if errorlevel 2 goto api_incorrecta
if errorlevel 1 (
    echo Esperando a la API web en http://localhost:%puerto_api%...
    start "amaSon - API web" "%ComSpec%" /d /c iniciar-api-web.bat %modo% || goto error
    call :esperar_api 180
    if errorlevel 2 goto api_incorrecta
    if errorlevel 1 (
        echo La API web no ha respondido. Revisa su ventana.
        goto error
    )
)

set "abrir=--open"
if /i "%~1"=="--sin-navegador" set "abrir="
call npm.cmd --prefix frontend run start -- %opciones_angular% %abrir%
if errorlevel 1 goto error
popd
exit /b 0

:api_incorrecta
echo El puerto %puerto_api% tiene una API que no coincide con el modo elegido.
echo Cierra esa API y vuelve a abrir el lanzador.

:error
popd
echo.
pause
exit /b 1

:esperar_api
powershell.exe -NoProfile -Command "[System.Net.WebRequest]::DefaultWebProxy = $null; $limite = (Get-Date).AddSeconds(%~1); do { try { $respuesta = Invoke-WebRequest -UseBasicParsing -Uri 'http://localhost:%puerto_api%/' -TimeoutSec 2 -MaximumRedirection 0; if ($respuesta.Headers['%cabecera_api%'] -eq '%valor_api%') { exit 0 }; exit 2 } catch {}; if ((Get-Date) -ge $limite) { exit 1 }; Start-Sleep -Seconds 1 } while ($true)"
exit /b %errorlevel%
