@echo off
setlocal EnableExtensions DisableDelayedExpansion
title amaSon - Web
pushd "%~dp0" || exit /b 1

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
if errorlevel 1 (
    echo Esperando a la API web en http://localhost:5065...
    start "amaSon - API web" "%ComSpec%" /d /c iniciar-api-web.bat || goto error
    call :esperar_api 180
    if errorlevel 1 (
        echo La API web no ha respondido. Revisa su ventana.
        goto error
    )
)

set "abrir=--open"
if /i "%~1"=="--sin-navegador" set "abrir="
call npm.cmd --prefix frontend run start -- %abrir%
if errorlevel 1 goto error
popd
exit /b 0

:error
popd
echo.
pause
exit /b 1

:esperar_api
powershell.exe -NoProfile -Command "[System.Net.WebRequest]::DefaultWebProxy = $null; $limite = (Get-Date).AddSeconds(%~1); do { try { $respuesta = Invoke-WebRequest -UseBasicParsing -Uri 'http://localhost:5065/' -TimeoutSec 2; if ($respuesta.Content -like '*funcionando. La web*') { exit 0 } } catch {}; if ((Get-Date) -ge $limite) { exit 1 }; Start-Sleep -Seconds 1 } while ($true)"
exit /b %errorlevel%
