@echo off
rem ============================================================
rem  amaSon - Pasa a calles de Malaga las direcciones de la base de datos
rem  Uso: doble clic. Guarda antes una copia en Documentos y pide confirmacion.
rem  Usa la conexion de la API de este PC y, si no esta guardada, la pide.
rem ============================================================
title amaSon - Direcciones de Malaga
cd /d "%~dp0"
chcp 65001 >nul
dotnet run sql\aplicar_malaga.cs
echo.
pause
