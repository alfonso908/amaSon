@echo off
setlocal EnableExtensions DisableDelayedExpansion
call "%~dp0iniciar-web.bat" --remoto %*
exit /b %errorlevel%
