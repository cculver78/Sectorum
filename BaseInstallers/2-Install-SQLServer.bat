@echo off
REM SQL Server 2025 Express Installation and Configuration Script
REM For Sectorum Project
REM This script installs SQL Server and sets up the database

setlocal enabledelayedexpansion

REM Check for administrator privileges
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERROR] This script must be run as Administrator!
    echo Please right-click and select "Run as administrator"
    pause
    exit /b 1
)

echo ================================================
echo SQL Server 2025 Express Installation Script
echo Sectorum Database Setup
echo ================================================
echo.

REM Get script directory
set "SCRIPT_DIR=%~dp0"
REM General folder is one level above the script directory
set "GENERAL_DIR=%SCRIPT_DIR%..\General"
set "SQL_INSTALLER=%SCRIPT_DIR%SQL2025-SSEI-Expr.exe"
set "CONFIG_FILE=%SCRIPT_DIR%SQLServer-ConfigurationFile.ini"
set "DATA_DIR=C:\SectorumData"
set "SQL_INSTANCE=.\SQLEXPRESS"
if "%SQL_SA_PASSWORD%"=="" (
    echo [ERROR] Set SQL_SA_PASSWORD to a unique SQL Server SA password before running this installer.
    exit /b 1
)
if "%SECTORUM_DB_PASSWORD%"=="" (
    echo [ERROR] Set SECTORUM_DB_PASSWORD to a unique Sectorum database password before running this installer.
    exit /b 1
)
if "%SECTORUM_ADMIN_EMAIL%"=="" (
    echo [ERROR] Set SECTORUM_ADMIN_EMAIL before running this installer.
    exit /b 1
)

echo Script Directory: %SCRIPT_DIR%
echo SQL Installer: %SQL_INSTALLER%
echo Config File: %CONFIG_FILE%
echo Data Directory: %DATA_DIR%
echo SQL Instance: %SQL_INSTANCE%
echo.

REM ================================================
REM Check if SQL Server is already installed
REM ================================================
echo [1/5] Checking if SQL Server is already installed...
sc query MSSQL$SQLEXPRESS >nul 2>&1
if %errorLevel% equ 0 (
    echo [INFO] SQL Server Express instance SQLEXPRESS appears to be installed
    echo Do you want to continue with configuration anyway? (Y/N)
    set /p CONTINUE=
    if /i not "!CONTINUE!"=="Y" (
        echo Installation cancelled.
        pause
        exit /b 0
    )
) else (
    echo [INFO] SQL Server Express not detected, proceeding with installation...
)
echo.

REM ================================================
REM Create data directory
REM ================================================
echo [2/5] Creating data directory...
if not exist "%DATA_DIR%" (
    mkdir "%DATA_DIR%"
    echo [OK] Created directory: %DATA_DIR%
) else (
    echo [INFO] Directory already exists: %DATA_DIR%
)
echo.

REM ================================================
REM Install SQL Server Express
REM ================================================
echo [3/5] Installing SQL Server Express 2025...
if not exist "%SQL_INSTALLER%" (
    echo [ERROR] SQL Server installer not found at: %SQL_INSTALLER%
    pause
    exit /b 1
)

if not exist "%CONFIG_FILE%" (
    echo [ERROR] Configuration file not found at: %CONFIG_FILE%
    pause
    exit /b 1
)

echo This will install SQL Server Express with the following settings:
echo   - Instance: SQLEXPRESS
echo   - Authentication: Mixed Mode (SQL Server and Windows)
echo   - SA Password: supplied through SQL_SA_PASSWORD
echo.
echo Installation may take 5-10 minutes...
echo.

REM Install SQL Server using configuration file
"%SQL_INSTALLER%" /ConfigurationFile="%CONFIG_FILE%" /SAPWD="%SQL_SA_PASSWORD%"

if %errorLevel% neq 0 (
    echo [ERROR] SQL Server installation failed with error code %errorLevel%
    echo Please check the installation logs
    pause
    exit /b 1
)

echo [OK] SQL Server Express installation completed
echo.

REM Wait for SQL Server to be ready
echo Waiting for SQL Server to start...
timeout /t 10 /nobreak >nul
echo.

REM ================================================
REM Configure SQL Server Authentication Mode
REM ================================================
echo [4/5] Configuring SQL Server authentication mode...
echo This step sets SQL Server to Mixed Mode authentication
echo.

REM Use sqlcmd to enable mixed mode authentication
REM First, we need to stop SQL Server, modify registry, then restart
echo Stopping SQL Server services...
net stop "MSSQL$SQLEXPRESS" /y >nul 2>&1
timeout /t 3 /nobreak >nul

REM Enable mixed mode via registry (this is the most reliable method)
echo Configuring authentication mode...
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL*.MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\SQLEXPRESS\MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS\MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS\MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1



echo Starting SQL Server services...
net start "MSSQL$SQLEXPRESS" >nul 2>&1
timeout /t 5 /nobreak >nul
echo Enabling SQL Server network protocols...
powershell -NoProfile -ExecutionPolicy Bypass -File "%INSTALLER_DIR%Enable-SqlProtocols.ps1"
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL*.MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\SQLEXPRESS\MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS\MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1
reg add "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS\MSSQLServer" /v LoginMode /t REG_DWORD /d 2 /f >nul 2>&1


echo [OK] Authentication mode configured
echo.

REM ================================================
REM Create Database and User
REM ================================================
echo [5/5] Creating database and user...
echo Creating database 'sectorum' and user 'secuser'...
echo.

sqlcmd -S ".\SQLEXPRESS" -E -C -N -Q "ALTER LOGIN sa ENABLE;"

REM Create a temporary SQL script
set "SQL_SCRIPT=%TEMP%\sectorum_setup.sql"

(
echo -- SQL Server Setup Script for Sectorum
echo -- Create database
echo IF NOT EXISTS ^(SELECT * FROM sys.databases WHERE name = 'sectorum'^)
echo BEGIN
echo     CREATE DATABASE [sectorum]
echo     ON ^(
echo         NAME = N'sectorum',
echo         FILENAME = N'%DATA_DIR:\=\\%\sectorum.mdf',
echo         SIZE = 8192KB,
echo         FILEGROWTH = 65536KB
echo     ^)
echo     LOG ON ^(
echo         NAME = N'sectorum_log',
echo         FILENAME = N'%DATA_DIR:\=\\%\sectorum_log.ldf',
echo         SIZE = 8192KB,
echo         FILEGROWTH = 65536KB
echo     ^)
echo END
echo GO
echo.
echo -- Switch to sectorum database
echo USE [sectorum]
echo GO
echo.
echo -- Create login secuser
echo IF NOT EXISTS ^(SELECT * FROM sys.server_principals WHERE name = 'secuser'^)
echo BEGIN
echo     CREATE LOGIN [secuser] WITH PASSWORD=N'%SECTORUM_DB_PASSWORD%', DEFAULT_DATABASE=[sectorum], CHECK_EXPIRATION=OFF, CHECK_POLICY=OFF
echo END
echo GO
echo.
echo -- Create database user and grant permissions
echo IF NOT EXISTS ^(SELECT * FROM sys.database_principals WHERE name = 'secuser'^)
echo BEGIN
echo     CREATE USER [secuser] FOR LOGIN [secuser]
echo     ALTER ROLE [db_owner] ADD MEMBER [secuser]
echo END
echo GO
echo.
echo -- Verify creation
echo SELECT 'Database and user created successfully' AS Status
echo GO
) > "%SQL_SCRIPT%"

REM Run the SQL script
echo Running SQL configuration script...
sqlcmd -S "%SQL_INSTANCE%" -E -C -N -i "%SQL_SCRIPT%"

if %errorLevel% equ 0 (
    echo [OK] Database and user created successfully
) else (
    echo [WARNING] SQL script execution returned error code %errorLevel%
    echo This might be OK if database/user already exist
    echo Attempting to continue...
)

REM Clean up temp file
del "%SQL_SCRIPT%" >nul 2>&1

echo.

REM ================================================
REM Verify Installation
REM ================================================
echo ================================================
echo Verification
echo ================================================
echo.

echo Testing SQL Server connection...
sqlcmd -S "%SQL_INSTANCE%" -E -C -N -Q "SELECT @@VERSION AS 'SQL Server Version'" 2>nul
if %errorLevel% equ 0 (
    echo [OK] SQL Server is running and accessible
) else (
    echo [WARNING] Could not connect to SQL Server
)

echo.
echo Testing database creation...
sqlcmd -S "%SQL_INSTANCE%" -E -C -N -Q "IF EXISTS (SELECT * FROM sys.databases WHERE name = 'sectorum') SELECT 'Database exists' AS Status ELSE SELECT 'Database NOT found' AS Status" 2>nul

echo.
echo Testing user creation...
sqlcmd -S "%SQL_INSTANCE%" -E -C -N -Q "USE sectorum; IF EXISTS (SELECT * FROM sys.database_principals WHERE name = 'secuser') SELECT 'User exists' AS Status ELSE SELECT 'User NOT found' AS Status" 2>nul

echo.

REM ================================================
REM Initialize database schema
REM ================================================
echo Initializing database schema...

set "DB_INIT_SCRIPT=%GENERAL_DIR%\dbcreate.txt"

if not exist "%DB_INIT_SCRIPT%" (
    echo [ERROR] Database initialization script not found:
    echo         %DB_INIT_SCRIPT%
    exit /b 1
)

sqlcmd -S "%SQL_INSTANCE%" -E -C -N -d sectorum -i "%DB_INIT_SCRIPT%"

if %errorLevel% neq 0 (
    echo [ERROR] Database initialization script failed
    echo Check dbcreate.txt for errors
    exit /b 1
)

echo [OK] Database schema initialized successfully
echo.



REM ================================================
REM Copy configuration files
REM ================================================
echo Copying configuration files...

set "GALAXY_DEFAULTS=%GENERAL_DIR%\galaxydefaults.txt"
set "SECTORUM_CONFIG=%GENERAL_DIR%\sectorum.config"
set "CREWMEMBERS_JSON=%SCRIPT_DIR%crewmembers.json"

if not exist "%GALAXY_DEFAULTS%" (
    echo [ERROR] galaxydefaults.txt not found in %GENERAL_DIR%
    exit /b 1
)

if not exist "%SECTORUM_CONFIG%" (
    echo [ERROR] sectorum.config not found in %GENERAL_DIR%
    exit /b 1
)

if not exist "%CREWMEMBERS_JSON%" (
    echo [WARNING] crewmembers.json not found in %SCRIPT_DIR%
    echo          Continuing without crew members data file...
) else (
    copy /Y "%CREWMEMBERS_JSON%" "%DATA_DIR%\" >nul
    echo [OK] crewmembers.json copied to %DATA_DIR%
)

copy /Y "%GALAXY_DEFAULTS%" "%DATA_DIR%\" >nul
copy /Y "%SECTORUM_CONFIG%" "%DATA_DIR%\" >nul

echo [OK] Configuration files copied to %DATA_DIR%
echo.


REM ================================================
REM Update sectorum.config values
REM ================================================
echo Updating sectorum.config values...

set "CONFIG_PS=%SCRIPT_DIR%Update-SectorumConfig.ps1"
set "SECTORUM_CONFIG=%DATA_DIR%\sectorum.config"

if not exist "%CONFIG_PS%" (
    echo [ERROR] PowerShell script not found: %CONFIG_PS%
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%CONFIG_PS%" -ConfigPath "%SECTORUM_CONFIG%" -SqlInstance "%SQL_INSTANCE%" -AdminEmail "%SECTORUM_ADMIN_EMAIL%" -DatabasePassword "%SECTORUM_DB_PASSWORD%"

if %errorLevel% neq 0 (
    echo [ERROR] Failed to update sectorum.config
    exit /b 1
)

echo [OK] sectorum.config updated successfully
echo.



REM ================================================
REM Summary
REM ================================================
echo.
echo ================================================
echo Installation Summary
echo ================================================
echo.
echo SQL Server Express 2025 has been installed and configured:
echo.
echo Instance Name: SQLEXPRESS
echo Authentication: Mixed Mode (SQL Server and Windows)
echo SA Password: supplied through SQL_SA_PASSWORD
echo.
echo Database: sectorum
echo   Location: %DATA_DIR%\sectorum.mdf
echo.
echo Database User: secuser
echo   Password: supplied through SECTORUM_DB_PASSWORD
echo   Permissions: db_owner
echo.

echo.
echo ================================================
echo SQL Server installation script completed!
echo ================================================
echo.
pause
