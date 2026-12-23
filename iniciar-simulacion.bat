@echo off
rem Logistica y web de clientes en una copia local de la base (README, "Practicar sin tocar los datos").
rem Con "iniciar-simulacion.bat --limpiar" se empieza con una copia nueva.
title amaSon - Simulacion de envios
cd /d "%~dp0"
if exist "%ProgramFiles%\nodejs\node.exe" set "PATH=%ProgramFiles%\nodejs;%PATH%"
node simulacion\iniciar.mjs %*
pause
