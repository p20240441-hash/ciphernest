@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>&1
if errorlevel 1 (
  echo .NET SDK not found. Install from https://dotnet.microsoft.com/download ^(SDK 8.0 or later^).
  exit /b 1
)
dotnet build -c Release
exit /b %ERRORLEVEL%
