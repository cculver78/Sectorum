@echo off
setlocal EnableExtensions EnableDelayedExpansion

REM ==================================================
REM Sectorum Prerequisites Installation Script
REM Windows Server 2025
REM ==================================================

REM --------------------------------------------------
REM Check for administrator privileges
REM --------------------------------------------------
net session >nul 2>&1
if errorlevel 1 (
    echo ERROR: This script must be run as Administrator!
    echo Please right-click and select "Run as administrator"
    pause
    exit /b 1
)

echo ================================================
echo Sectorum Prerequisites Installation Script
echo Windows Server 2025
echo ================================================
echo.

REM --------------------------------------------------
REM Paths
REM --------------------------------------------------
set "INSTALLER_DIR=%~dp0"
set "FLUTTER_INSTALL_DIR=C:\src"

echo Installer Directory: %INSTALLER_DIR%
echo Flutter Install Directory: %FLUTTER_INSTALL_DIR%
echo.

REM ==================================================
REM 1. Install .NET Framework 4.7.2
REM ==================================================
echo Step 1 of 6: Installing .NET Framework 4.7.2...

if exist "%INSTALLER_DIR%NDP472-KB4054530-x86-x64-AllOS-ENU.exe" (
    echo Running .NET Framework 4.7.2 installer...
    "%INSTALLER_DIR%NDP472-KB4054530-x86-x64-AllOS-ENU.exe" /q /norestart
    set "INSTALL_RESULT=!errorlevel!"

    if "!INSTALL_RESULT!"=="0" (
        echo OK: .NET Framework 4.7.2 installed successfully
    ) else (
        echo WARNING: .NET Framework installer returned error code !INSTALL_RESULT!
        echo This may be expected if it is already installed or a reboot is required
    )
) else (
    echo ERROR: .NET Framework installer not found!
)
echo.

REM ==================================================
REM 2. Install Git
REM ==================================================
echo Step 2 of 6: Installing Git...

if exist "%INSTALLER_DIR%Git-2.52.0-64-bit.exe" (
    echo Running Git installer...
    "%INSTALLER_DIR%Git-2.52.0-64-bit.exe" /VERYSILENT /NORESTART /SUPPRESSMSGBOXES
    set "INSTALL_RESULT=!errorlevel!"

    if "!INSTALL_RESULT!"=="0" (
        echo OK: Git installed successfully
        set "PATH=%PATH%;C:\Program Files\Git\bin;C:\Program Files\Git\cmd"
    ) else (
        echo WARNING: Git installer returned error code !INSTALL_RESULT!
    )
) else (
    echo ERROR: Git installer not found!
)
echo.

REM ==================================================
REM 3. Install SQL Server Express 2025
REM ==================================================
echo Step 3 of 6: Installing SQL Server Express 2025...
echo NOTE: SQL Server installation requires manual input
echo.

if exist "%INSTALLER_DIR%SQL2025-SSEI-Expr.exe" (
    echo IMPORTANT DURING SETUP:
    echo   - Choose BASIC INSTALLATION
    echo   - Click CLOSE when installation is complete
    echo   - Default instance name is SQLEXPRESS
    echo.
    pause
    start /wait "" "%INSTALLER_DIR%SQL2025-SSEI-Expr.exe"
    set "INSTALL_RESULT=!errorlevel!"

    if "!INSTALL_RESULT!"=="0" (
        echo OK: SQL Server Express installation completed
    ) else (
        echo WARNING: SQL Server installer exited with code !INSTALL_RESULT!
    )
) else (
    echo ERROR: SQL Server Express installer not found!
)
echo.

REM ==================================================
REM 4. Install SQL Server Management Studio
REM ==================================================
echo Step 4 of 6: Installing SQL Server Management Studio...

if exist "%INSTALLER_DIR%vs_SSMS.exe" (
    echo Running SSMS installer...
    "%INSTALLER_DIR%vs_SSMS.exe" /Install /Quiet /Norestart
    set "INSTALL_RESULT=!errorlevel!"

    if "!INSTALL_RESULT!"=="0" (
        echo OK: SSMS installed successfully
    ) else (
        echo WARNING: SSMS installer returned error code !INSTALL_RESULT!
    )
) else (
    echo ERROR: SSMS installer not found!
)
echo.

REM ==================================================
REM 5. Extract Flutter SDK
REM ==================================================
echo Step 5 of 6: Installing Flutter SDK...

REM Check if Flutter is already in SYSTEM PATH
echo %PATH% | find /I "C:\src\flutter\bin" >nul
if errorlevel 1 (
    setx PATH "%PATH%;C:\src\flutter\bin" /M
    echo OK: Flutter added to SYSTEM PATH
) else (
    echo INFO: Flutter already present in SYSTEM PATH
)

certutil -generateSSTFromWU roots.sst
certutil -addstore -f root roots.sst
reg add "HKLM\SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL\Protocols\TLS 1.2\Client" /v Enabled /t REG_DWORD /d 1 /f
reg add "HKLM\SYSTEM\CurrentControlSet\Control\SecurityProviders\SCHANNEL\Protocols\TLS 1.2\Client" /v DisabledByDefault /t REG_DWORD /d 0 /f

if exist "%INSTALLER_DIR%flutter_windows_3.22.3-stable.zip" (

    if not exist "%FLUTTER_INSTALL_DIR%" (
        mkdir "%FLUTTER_INSTALL_DIR%"
    )

    if exist "%FLUTTER_INSTALL_DIR%\bin\flutter.bat" (
        echo INFO: Flutter already appears to be installed
    ) else (
        echo Extracting Flutter SDK...
        powershell -NoProfile -Command ^
            "Expand-Archive -Path '%INSTALLER_DIR%flutter_windows_3.22.3-stable.zip' -DestinationPath '%FLUTTER_INSTALL_DIR%' -Force"

        set "INSTALL_RESULT=!errorlevel!"

        if "!INSTALL_RESULT!"=="0" (
            echo OK: Flutter SDK extracted successfully
            set "PATH=%PATH%;%FLUTTER_INSTALL_DIR%\flutter\bin"

            echo Running flutter doctor...
            "%FLUTTER_INSTALL_DIR%\flutter\bin\flutter.bat" doctor
        ) else (
            echo ERROR: Flutter extraction failed
        )
    )
) else (
    echo ERROR: Flutter SDK zip file not found!  GET IT FROM HERE:  https://storage.googleapis.com/flutter_infra_release/releases/stable/windows/flutter_windows_3.22.3-stable.zip
    echo and extract it to c:\src so its c:\src\flutter
)
echo.

REM ==================================================
REM 6. Install Visual Studio
REM ==================================================
echo Step 6 of 6: Installing Visual Studio...
echo NOTE: Visual Studio requires manual workload selection
echo.

if exist "%INSTALLER_DIR%VisualStudioSetup.exe" (
    echo REQUIRED WORKLOADS:
    echo   - ASP.NET and web development
    echo   - .NET desktop development
    echo   - Desktop development with C++
    echo.
    pause
    start "" "%INSTALLER_DIR%VisualStudioSetup.exe"
    echo INFO: Visual Studio installer launched
) else (
    echo ERROR: Visual Studio installer not found!
)
echo.

REM ==================================================
REM 7. Flutter to SYSTEM PATH
REM ==================================================
echo Adding Flutter to SYSTEM PATH...

REM Check if Flutter is already in SYSTEM PATH
echo %PATH% | find /I "C:\src\flutter\bin" >nul
if errorlevel 1 (
    setx PATH "%PATH%;C:\src\flutter\bin" /M
    echo OK: Flutter added to SYSTEM PATH
) else (
    echo INFO: Flutter already present in SYSTEM PATH
)

REM ==================================================
REM Summary
REM ==================================================
echo ================================================
echo Installation Summary
echo ================================================
echo.
echo [1] .NET Framework 4.7.2
echo [2] Git
echo [3] SQL Server Express 2025
echo [4] SQL Server Management Studio
echo [5] Flutter SDK at %FLUTTER_INSTALL_DIR%
echo [6] Visual Studio (manual completion required)
echo [7] Flutter added to SYSTEM PATH
echo.
echo NEXT STEPS:
echo   - Reboot server (recommended)
echo   - Log in as Administrator
echo   - Run the next script: Install-SQLServer.bat (this will install the database and create the secuser account)
echo   - Follow projectinstallinstructions.txt
echo.
echo ================================================
echo Script completed
echo ================================================
echo.
pause
endlocal
