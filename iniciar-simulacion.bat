@echo off
rem Simula envios con la API en una copia local de la base (README, "Simular envios con la API").
rem Con "iniciar-simulacion.bat --limpiar" se empieza con una copia nueva.
title amaSon - Simulacion de envios
cd /d "%~dp0"
if exist "%ProgramFiles%\nodejs\node.exe" set "PATH=%ProgramFiles%\nodejs;%PATH%"
node simulacion\iniciar.mjs %*
pause
