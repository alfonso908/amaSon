@echo off
setlocal EnableExtensions DisableDelayedExpansion
title amaSon - API web
pushd "%~dp0" || exit /b 1

dotnet --list-sdks 2>nul | findstr /b /c:"10." >nul
if errorlevel 1 (
    echo Instala el SDK de .NET 10 para Windows y vuelve a abrir el lanzador.
    goto error
)

set "UseSharedCompilation=false"
set "artefactos=obj/web-local"
set "perfil=http"
set "ArranqueLocal="
set "ArranqueRemoto="
if /i "%~1"=="--local" set "ArranqueLocal=true"
if /i "%~1"=="--remoto" (
    set "ArranqueRemoto=true"
    set "artefactos=obj/web-remota"
    set "perfil=http-remoto"
)
dotnet run --project backend/AmaSon.Api --launch-profile %perfil% --disable-build-servers --artifacts-path %artefactos%
if errorlevel 1 (
    echo No se pudo ejecutar la API web. Revisa el error de arriba.
    goto error
)

popd
exit /b 0

:error
popd
echo.
pause
exit /b 1
