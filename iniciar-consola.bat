@echo off
rem Consola de envios unida a la web normal (README, "Simular envios con la API").
rem La API tiene que estar en marcha en el puerto 5065. Cambia los datos de verdad.
title amaSon - Consola de envios
cd /d "%~dp0"
if exist "%ProgramFiles%\nodejs\node.exe" set "PATH=%ProgramFiles%\nodejs;%PATH%"
node simulacion\iniciar.mjs --web-normal
pause
