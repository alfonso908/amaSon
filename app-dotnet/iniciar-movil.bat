@echo off
setlocal
title amaSon - Lanzador Android por USB
cd /d "%~dp0"

set "ADB=adb.exe"
for %%D in ("%ANDROID_HOME%" "%ANDROID_SDK_ROOT%" "%LOCALAPPDATA%\Android\Sdk" "%ProgramFiles(x86)%\Android\android-sdk") do (
    if not "%%~D"=="" if exist "%%~D\platform-tools\adb.exe" (
        set "ANDROID_HOME=%%~D"
        set "ADB=%%~D\platform-tools\adb.exe"
        goto revisar_movil
    )
)
where adb.exe >nul 2>&1
if errorlevel 1 (
    echo ERROR: falta ADB. Instala Android SDK Platform-Tools y configura ANDROID_HOME.
    goto error
)

:revisar_movil
"%ADB%" -d get-state >nul
if errorlevel 1 (
    echo Conecta un solo Android por USB, activa la depuracion USB y acepta el aviso en el movil.
    goto error
)
set "ABI="
set "RUNTIME="
for /f "delims=" %%A in ('call "%ADB%" -d shell getprop ro.product.cpu.abi') do set "ABI=%%A"
if "%ABI%"=="arm64-v8a" set "RUNTIME=android-arm64"
if "%ABI%"=="armeabi-v7a" set "RUNTIME=android-arm"
if "%ABI%"=="x86_64" set "RUNTIME=android-x64"
if "%ABI%"=="x86" set "RUNTIME=android-x86"
if not defined RUNTIME (
    echo ERROR: no se pudo identificar una arquitectura Android compatible. ABI: %ABI%
    goto error
)
set "APK=src\AmaSonReparto\bin\movil\%RUNTIME%\com.amason.reparto-Signed.apk"

curl.exe -fsS --max-time 2 -o nul http://localhost:5164/openapi/v1.json 2>nul
if not errorlevel 1 goto api_lista

echo Arrancando la API en otra ventana...
start "amaSon API" cmd /k dotnet run --project src\AmaSonApi --launch-profile http
set /a intentos=0

:esperar_api
curl.exe -fsS --max-time 2 -o nul http://localhost:5164/openapi/v1.json 2>nul
if not errorlevel 1 goto api_lista
set /a intentos+=1
if %intentos% geq 60 (
    echo ERROR: la API no responde. Revisa la ventana "amaSon API".
    goto error
)
powershell.exe -NoProfile -Command "Start-Sleep -Seconds 2"
goto esperar_api

:api_lista
"%ADB%" -d reverse tcp:5164 tcp:5164
if errorlevel 1 goto error

echo Compilando amaSon. La primera compilacion puede tardar varios minutos...
rem Usar una ruta corta para el empaquetador de Android en Windows.
set "UNIDAD="
for %%L in (Q Z Y X W V U T S R P O N M L K J I H G F E D) do (
    subst %%L: "%CD%" >nul 2>&1
    if not errorlevel 1 (
        set "UNIDAD=%%L:"
        goto compilar
    )
)

:compilar
if defined UNIDAD pushd "%UNIDAD%\"
dotnet build src\AmaSonReparto -f net10.0-android -r %RUNTIME% -t:SignAndroidPackage -m:1 -nr:false ^
    -p:IntermediateOutputPath=obj/movil/%RUNTIME%/ -p:OutputPath=bin/movil/%RUNTIME%/ -p:EmbedAssembliesIntoApk=true
set "RESULTADO=%errorlevel%"
if defined UNIDAD (
    popd
    subst %UNIDAD% /d
)
if not "%RESULTADO%"=="0" goto error

:instalar
echo Instalando y abriendo amaSon en el movil...
"%ADB%" -d install -r -t "%APK%"
if errorlevel 1 goto error
set "ACTIVIDAD="
for /f "delims=" %%A in ('call "%ADB%" -d shell cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -p com.amason.reparto ^| findstr /b /c:"com.amason.reparto/"') do set "ACTIVIDAD=%%A"
if not defined ACTIVIDAD (
    echo ERROR: Android no encuentra la actividad de inicio de amaSon.
    goto error
)
"%ADB%" -d shell am start -W -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -n "%ACTIVIDAD%" | findstr /b /c:"Status: ok"
if errorlevel 1 (
    echo ERROR: Android no pudo abrir amaSon.
    goto error
)
exit /b 0

:error
pause
exit /b 1
