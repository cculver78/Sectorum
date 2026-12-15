@echo off
setlocal

cd /d "%~dp0react-client"
if errorlevel 1 (
    echo Could not find the react-client directory.
    pause
    exit /b 1
)

set "VITE_API_TARGET=https://game.sectorum.net"
call npm run desktop:dev
set "exit_code=%ERRORLEVEL%"

if not "%exit_code%"=="0" pause
exit /b %exit_code%
