@echo off
setlocal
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

if /i "%~1"=="local" (
    call :arrancar_api_local
    if errorlevel 1 exit /b 1
    set "PUERTO_API=5165"
    set "VENTANA_API=amaSon API local"
    rem La app se compila para usar la API del PC en vez de la de Render
    set "OPCION_API=-p:ApiLocal=true"
) else (
    set "PUERTO_API=5164"
    set "VENTANA_API=amaSon API"
    set "OPCION_API="
    curl.exe -s -o nul http://localhost:5164/openapi/v1.json
    if errorlevel 1 start "amaSon API" cmd /k dotnet run --project src\AmaSonApi --launch-profile http
)

rem La app Android siempre conecta al puerto 5164 del movil.
adb -d reverse tcp:5164 tcp:%PUERTO_API% >nul
if errorlevel 1 (
    echo ERROR: no se pudo conectar el movil con la API del PC.
    pause
    exit /b 1
)

rem 4. Compilar, instalar y abrir la app en el movil (-d = el movil del cable, no el emulador)
rem AAPT2 necesita rutas cortas y sin tildes al empaquetar los recursos.
set "UNIDAD_PROYECTO="
set "UNIDAD_PERFIL="
call :asignar_unidad "%CD%" UNIDAD_PROYECTO
call :asignar_unidad "%USERPROFILE%" UNIDAD_PERFIL
if not defined UNIDAD_PROYECTO goto error_unidades
if not defined UNIDAD_PERFIL goto error_unidades

set "SDK_COMPILACION=%SDK%"
if /i "%SDK%"=="%USERPROFILE%\AppData\Local\Android\Sdk" set "SDK_COMPILACION=%UNIDAD_PERFIL%\AppData\Local\Android\Sdk"
if not defined NUGET_PACKAGES if exist "%USERPROFILE%\.nuget\packages\" set "NUGET_PACKAGES=%UNIDAD_PERFIL%\.nuget\packages"
pushd %UNIDAD_PROYECTO%\ || goto error_unidades

echo Compilando e instalando la app en el movil (la primera vez tarda varios minutos)...
call :compilar_android
if errorlevel 1 (
    rem A veces falla porque otra compilacion, por ejemplo iniciar.bat, usaba la misma carpeta obj.
    rem Se borran los archivos temporales de Android y se intenta otra vez.
    echo.
    echo Ha fallado. Limpiando los archivos temporales de Android y reintentando...
    rmdir /s /q "src\AmaSonReparto\obj\Debug\net10.0-android" 2>nul
    call :compilar_android
)
set "RESULTADO=%errorlevel%"
popd
call :liberar_unidades
if not "%RESULTADO%"=="0" (
    echo.
    echo ERROR: no se pudo instalar la app. Revisa los mensajes de arriba.
    pause
    exit /b 1
)

echo.
echo Listo: la app esta abierta en el movil.
echo Deja el cable conectado y la ventana "%VENTANA_API%" abierta mientras la usas.
pause
exit /b 0

:arrancar_api_local
call :comprobar_api_local
if not errorlevel 1 exit /b 0

set "Datos__Temporales=true"
set "ASPNETCORE_ENVIRONMENT=Development"
start "amaSon API local" /min cmd /k dotnet run --project src\AmaSonApi --no-launch-profile -- --urls http://localhost:5165
for /l %%i in (1,1,60) do (
    call :comprobar_api_local
    if not errorlevel 1 exit /b 0
    timeout /t 2 /nobreak >nul
)
echo ERROR: la API de prueba no responde en el puerto 5165. Revisa la ventana "amaSon API local".
pause
exit /b 1

:comprobar_api_local
curl.exe --silent --fail --max-time 2 --output nul --header "Content-Type: application/json" --data "{\"email\":\"javier.lopez@example.com\",\"password\":\"1234\"}" http://localhost:5165/api/auth/login
exit /b %errorlevel%

:compilar_android
dotnet build src\AmaSonReparto -t:Run -f net10.0-android -p:AndroidSdkDirectory="%SDK_COMPILACION%" -p:AdbTarget=-d %OPCION_API%
exit /b %errorlevel%

:asignar_unidad
for %%D in (V: W: X: Y: Z: U: T: S: R:) do (
    subst %%D "%~1" >nul 2>&1
    if not errorlevel 1 (
        set "%~2=%%D"
        exit /b 0
    )
)
exit /b 1

:error_unidades
call :liberar_unidades
echo ERROR: no se pudo crear una ruta temporal para la compilacion Android.
pause
exit /b 1

:liberar_unidades
if defined UNIDAD_PERFIL subst %UNIDAD_PERFIL% /d
if defined UNIDAD_PROYECTO subst %UNIDAD_PROYECTO% /d
exit /b 0
