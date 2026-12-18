@echo off
setlocal
title amaSon - Web
cd /d "%~dp0"

where npm.cmd >nul 2>&1
if errorlevel 1 (
    echo Instala Node.js 22 o superior para ejecutar Angular.
    goto error
)

if not exist "frontend\node_modules\.bin\ng.cmd" (
    echo Instalando las dependencias del frontend...
    call npm ci --prefix frontend
    if errorlevel 1 goto error
)

curl.exe --noproxy "*" --fail --silent --max-time 2 http://localhost:5065/ | findstr /c:"funcionando. La web" >nul
if errorlevel 1 (
    echo Esperando a la API web en http://localhost:5065...
    start "amaSon - API web" "%~dp0iniciar-api-web.bat"
    powershell.exe -NoProfile -Command "$limite = (Get-Date).AddSeconds(90); do { if ((curl.exe --noproxy '*' --fail --silent --max-time 2 http://localhost:5065/) -like '*funcionando. La web*') { exit 0 }; Start-Sleep -Seconds 1 } while ((Get-Date) -lt $limite); exit 1"
    if errorlevel 1 (
        echo La API web no ha respondido. Revisa su ventana.
        goto error
    )
)

call npm --prefix frontend run start -- --open
if not errorlevel 1 exit /b 0

:error
echo.
pause
exit /b 1
