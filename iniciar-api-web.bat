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
dotnet run --project backend/AmaSon.Api --launch-profile http --disable-build-servers --artifacts-path obj/web-local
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
