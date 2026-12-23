@echo off
rem Aplicacion de logistica con los datos de verdad (README, "Aplicacion de logistica").
rem Usa la API del puerto 5065; si no esta en marcha, la arranca.
setlocal
title amaSon - Logistica
cd /d "%~dp0"
if exist "%ProgramFiles%\nodejs\node.exe" set "PATH=%ProgramFiles%\nodejs;%PATH%"
if not exist "frontend\node_modules" call npm ci --prefix frontend
curl.exe --silent --max-time 3 --output nul http://localhost:5065/
if errorlevel 1 start "amaSon API" cmd /k dotnet run --project backend\AmaSon.Api --launch-profile http
echo.
echo  Logistica: http://localhost:4400
echo  Para terminar, cierra esta ventana.
echo.
cd frontend
call npx ng serve logistica --host 0.0.0.0 --port 4400
pause
