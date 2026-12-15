@echo off
setlocal

set DB_SERVER=%COMPUTERNAME%\SQLEXPRESS
set DB_NAME=sectorum
set DB_USER=secuser
if "%DB_PASSWORD%"=="" (
    echo [ERROR] Set DB_PASSWORD before running this script.
    exit /b 1
)
set SQL_CLEAR_FILE=erasedb.dat
set SQL_CREATE_FILE=dbcreate.txt

sqlcmd -S %DB_SERVER% -d %DB_NAME% -U %DB_USER% -P %DB_PASSWORD% -i %SQL_CLEAR_FILE%
sqlcmd -S %DB_SERVER% -d %DB_NAME% -U %DB_USER% -P %DB_PASSWORD% -i %SQL_CREATE_FILE%

copy /Y galaxydefaults.txt C:\sectorumdata\
copy /Y sectorum.config C:\sectorumdata\

powershell -Command "& {$computername = $env:COMPUTERNAME; (Get-Content C:\sectorumdata\sectorum.config) | Foreach-Object {$_ -replace 'DESKTOP-MJ1', $computername} | Set-Content C:\sectorumdata\sectorum.config}"

endlocal

pause
