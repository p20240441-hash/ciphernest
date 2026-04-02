@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>&1
if errorlevel 1 (
  echo .NET SDK not found. Install from https://dotnet.microsoft.com/download ^(SDK 8.0 or later^).
  exit /b 1
)

rem Output folder with FileEncryptor.exe (no separate .NET install needed on target PC)
set "OUT=%~dp0publish\win-x64"
echo Publishing self-contained app to:
echo   %OUT%
echo.

dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:PublishTrimmed=false ^
  -o "%OUT%"

if errorlevel 1 exit /b %ERRORLEVEL%

echo.
echo Done. Run:
echo   "%OUT%\FileEncryptor.exe"
echo.
echo Note: First launch may be slightly slower while files unpack from the single-file bundle.
exit /b 0
