@echo off
rem ============================================================
rem  amaSon - Instala la app en tu movil Android por cable USB
rem  Uso: conecta el movil por USB (con la Depuracion USB activada)
rem       y haz doble clic en este archivo.
rem  La app se abre sola en el movil y usa la API de este PC por el cable.
rem ============================================================
title amaSon - Instalar en el movil
cd /d "%~dp0"

set "SDK=%LOCALAPPDATA%\Android\Sdk"
set "PATH=%SDK%\platform-tools;%PATH%"
if not exist "%SDK%\platform-tools\adb.exe" (
    echo ERROR: no encuentro el SDK de Android en "%SDK%".
    echo Instala Android Studio o el SDK de Android y vuelve a probar.
    pause
    exit /b 1
)

rem 1. Esperar a que el movil este conectado y con la depuracion USB aceptada
echo Buscando el movil por USB...
adb start-server >nul 2>&1
:buscar_movil
set "ESTADO="
for /f "delims=" %%e in ('adb -d get-state 2^>^&1') do set "ESTADO=%%e"
if "%ESTADO%"=="device" goto movil_listo
echo.
echo No se detecta el movil (%ESTADO%).
echo  - Conectalo por USB con un cable de datos.
echo  - Activa "Depuracion USB" en Ajustes ^> Opciones de desarrollador.
echo  - Acepta en el movil el aviso "Permitir depuracion USB".
echo Pulsa una tecla para volver a intentarlo (o cierra la ventana para salir).
pause >nul
goto buscar_movil

:movil_listo
echo Movil conectado.

rem 2. Que el localhost:5164 del movil vaya a la API de este PC (por el cable)
adb -d reverse tcp:5164 tcp:5164 >nul
if errorlevel 1 (
    echo ERROR: no se pudo conectar el movil con la API del PC.
    pause
    exit /b 1
)

rem 3. Arrancar la API en otra ventana (si no estaba ya arrancada)
curl.exe -s -o nul http://localhost:5164/openapi/v1.json
if %errorlevel%==0 (
    echo La API ya estaba arrancada.
) else (
    echo Arrancando la API en otra ventana...
    start "amaSon API" cmd /k dotnet run --project src\AmaSonApi --launch-profile http
)

rem 4. Compilar, instalar y abrir la app en el movil (-d = el movil del cable, no el emulador)
echo Compilando e instalando la app en el movil (la primera vez tarda varios minutos)...
call :compilar_android
if errorlevel 1 (
    rem A veces falla porque otra compilacion, por ejemplo iniciar.bat, usaba la misma carpeta obj.
    rem Se borran los archivos temporales de Android y se intenta otra vez.
    echo.
    echo Ha fallado. Limpiando los archivos temporales de Android y reintentando...
    rmdir /s /q "src\AmaSonReparto\obj\Debug\net10.0-android" 2>nul
    dotnet build src\AmaSonReparto -t:Run -f net10.0-android -p:AndroidSdkDirectory="%SDK%" -p:AdbTarget=-d
)
if errorlevel 1 (
    echo.
    echo ERROR: no se pudo instalar la app. Revisa los mensajes de arriba.
    pause
    exit /b 1
)

echo.
echo Listo: la app esta abierta en el movil.
echo Deja el cable conectado y la ventana "amaSon API" abierta mientras la usas.
pause

exit /b 0

:compilar_android
setlocal
rem aapt2 necesita rutas cortas y sin acentos para el proyecto y el SDK.
call :asignar_unidad PROYECTO "%CD%"
if errorlevel 1 exit /b 1
call :asignar_unidad PERFIL "%USERPROFILE%"
if errorlevel 1 (
    subst %PROYECTO% /d
    exit /b 1
)

set "SDK_COMPILACION=%SDK%"
if /i "%SDK%"=="%USERPROFILE%\AppData\Local\Android\Sdk" set "SDK_COMPILACION=%PERFIL%\AppData\Local\Android\Sdk"
if not defined NUGET_PACKAGES set "NUGET_PACKAGES=%PERFIL%\.nuget\packages"
set "TEMP=%PROYECTO%\artifacts\android-temp"
set "TMP=%TEMP%"
if not exist "%TEMP%\." mkdir "%TEMP%"

pushd "%PROYECTO%\"
dotnet build src\AmaSonReparto -t:Run -f net10.0-android --artifacts-path "%PROYECTO%\artifacts\android-usb" --disable-build-servers -p:AndroidSdkDirectory="%SDK_COMPILACION%" -p:AdbTarget=-d
set "RESULTADO=%ERRORLEVEL%"
popd
subst %PERFIL% /d
subst %PROYECTO% /d
exit /b %RESULTADO%

:asignar_unidad
for %%D in (R S T U V W X Y Z) do (
    if not exist "%%D:\." (
        subst %%D: "%~2" >nul 2>&1
        if not errorlevel 1 (
            set "%~1=%%D:"
            exit /b 0
        )
    )
)
echo ERROR: no se pudo asignar una unidad temporal para "%~2".
exit /b 1
