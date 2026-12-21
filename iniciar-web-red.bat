@echo off
rem ============================================================
rem  amaSon - Arranca la API y la web por HTTPS para abrirla desde
rem  el movil y el portatil (https://IP-DE-ESTE-PC:4200).
rem  HTTPS hace falta para la camara del movil (escaner de QR).
rem  Usa la conexion a MySQL del .env o de user-secrets (README, secciones 1 y 2).
rem  La primera vez, abre el puerto 4200 en el firewall (README, seccion 3c).
rem  Para terminar: cierra esta ventana y la de "amaSon API".
rem ============================================================
setlocal
title amaSon - Web en red
cd /d "%~dp0"

rem La IP de este PC en la red. Con la zona wifi de Windows encendida (para redes que aislan
rem los dispositivos, como la del instituto) es 192.168.137.1; si no, la del adaptador con salida a Internet
set "IP="
for /f "usebackq delims=" %%a in (`powershell -NoProfile -Command "$z = Get-NetIPAddress -AddressFamily IPv4 -IPAddress 192.168.137.1 -ErrorAction SilentlyContinue; if ($z) { '192.168.137.1' } else { Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } | Select-Object -First 1 | ForEach-Object { $_.IPv4Address.IPAddress } }"`) do set "IP=%%a"
if not defined IP (
    echo No se encuentra la IP de este PC. Conectate a la wifi o al cable y vuelve a abrir este archivo.
    pause
    exit /b 1
)
set "WEB=https://%IP%:4200"

set "COMPROBAR_API=curl.exe --silent --max-time 2 --output nul http://localhost:5065/"

%COMPROBAR_API%
if not errorlevel 1 (
    echo La API ya responde en el puerto 5065: se usa esa.
    echo OJO: si no la abrio este archivo, el pago con tarjeta vuelve a localhost y no al movil.
    goto web
)

rem Sin conexion a MySQL la API se cierra nada mas arrancar. Solo se mira si existe, sin mostrarla
if exist .env goto arrancar_api
if defined ConnectionStrings__Amason goto arrancar_api
dotnet user-secrets list --project backend\AmaSon.Api 2>nul | findstr /r /c:"^ConnectionStrings:Amason = ." >nul
if not errorlevel 1 goto arrancar_api
echo.
echo No hay conexion a MySQL guardada en este PC: la API no puede arrancar.
echo Copia .env.example como .env y rellena los datos BD_ (README, seccion 1),
echo o guarda ConnectionStrings:Amason con user-secrets (README, seccion 2).
pause
exit /b 1

:arrancar_api
rem Los enlaces que da la API (vuelta del pago, correos) van a la direccion de la red, no a localhost
set "Redsys__UrlVuelta=%WEB%/pedido/resultado"
set "Correo__UrlWeb=%WEB%"
set "Correo__UrlRestablecer=%WEB%/restablecer"

rem Sin Jwt:Clave guardada, una clave para esta sesion: al cerrar la API hay que volver a entrar
if defined Jwt__Clave goto clave_lista
dotnet user-secrets list --project backend\AmaSon.Api 2>nul | findstr /r /c:"^Jwt:Clave = ." >nul
if not errorlevel 1 goto clave_lista
for /f %%k in ('powershell -NoProfile -Command "[guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')"') do set "Jwt__Clave=%%k"
:clave_lista

echo Arrancando la API (la primera vez tarda un poco en compilar)...
start "amaSon API" cmd /k dotnet run --project backend\AmaSon.Api --launch-profile http

for /l %%i in (1,1,90) do (
    %COMPROBAR_API%
    if not errorlevel 1 goto web
    "%SystemRoot%\System32\timeout.exe" /t 2 /nobreak >nul
)
echo La API no responde. Revisa la ventana "amaSon API".
pause
exit /b 1

:web
rem Angular pide Node 22.22 o mas nuevo: si esta el Node de Program Files, va primero
if exist "%ProgramFiles%\nodejs\node.exe" set "PATH=%ProgramFiles%\nodejs;%PATH%"
cd frontend
if not exist node_modules (
    echo Instalando las dependencias de la web...
    call npm install
    if errorlevel 1 (
        echo No se pudieron instalar las dependencias.
        pause
        exit /b 1
    )
)

echo.
echo ============================================================
echo  Abre en el movil Y en este portatil:  %WEB%
echo  (los dos con esta misma direccion, no con localhost)
echo  El navegador avisa de que el certificado no es seguro:
echo  pulsa Avanzado y Continuar. Asi funciona la camara.
echo  Si la IP cambia al reconectar la wifi, vuelve a abrir este archivo.
echo  Deja esta ventana abierta mientras se use la web.
echo ============================================================
echo.

call npx ng serve --host 0.0.0.0 --port 4200 --ssl
echo.
echo La web se ha detenido. Cierra tambien la ventana "amaSon API".
pause
