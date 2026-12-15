@ech off
REM 1. Build Flutter web (if Flutter SDK is installed on server)
cd C:\deploy\sectorum
if "%GOOGLE_CLIENT_ID%"=="" (
  echo ERROR: Set GOOGLE_CLIENT_ID to the Google OAuth web client ID before building.
  pause
  exit /b 1
)
flutter build web --release --base-href /old/ --dart-define=GOOGLE_CLIENT_ID=%GOOGLE_CLIENT_ID%
pause
cd C:\deploy\BaseInstallers

powershell -NoProfile -ExecutionPolicy Bypass -File "Deploy-Sectorum-IIS.ps1"
pause
