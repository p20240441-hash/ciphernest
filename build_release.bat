@echo off
setlocal enableextensions

cd /d "%~dp0"

set "APP_NAME=file-encryptor"
set "VENV_DIR=.venv"
set "ICON_PATH=assets\app.ico"
set "VERSION_FILE=version_info.txt"

echo [1/5] Creating virtual environment (if needed)...
if not exist "%VENV_DIR%\Scripts\python.exe" (
    python -m venv "%VENV_DIR%"
    if errorlevel 1 (
        echo Failed to create virtual environment.
        exit /b 1
    )
)

echo [2/5] Installing dependencies...
"%VENV_DIR%\Scripts\python.exe" -m pip install --upgrade pip
if errorlevel 1 exit /b 1
"%VENV_DIR%\Scripts\pip.exe" install -r requirements.txt pyinstaller
if errorlevel 1 exit /b 1

echo [3/5] Building executable...
set "PYI_ARGS=--noconfirm --clean --onefile --name %APP_NAME% --add-data templates;templates --add-data static;static --version-file %VERSION_FILE%"
if exist "%ICON_PATH%" (
    echo Icon found: %ICON_PATH%
    set "PYI_ARGS=%PYI_ARGS% --icon %ICON_PATH%"
) else (
    echo Icon not found. Place an icon at "%ICON_PATH%" to embed branding.
)

"%VENV_DIR%\Scripts\pyinstaller.exe" %PYI_ARGS% --noconsole app.py
if errorlevel 1 (
    echo Executable build failed.
    exit /b 1
)

echo [4/5] Checking executable output...
if not exist "dist\%APP_NAME%.exe" (
    echo dist\%APP_NAME%.exe not found.
    exit /b 1
)
echo Built: dist\%APP_NAME%.exe

echo [5/5] Building installer (if Inno Setup is installed)...
where iscc >nul 2>nul
if errorlevel 1 (
    echo Inno Setup compiler not found in PATH. Skipping installer build.
    echo Install Inno Setup and run: iscc installer.iss
    goto :done
)

iscc installer.iss
if errorlevel 1 (
    echo Installer build failed.
    exit /b 1
)
echo Built: installer-dist\FileEncryptorSetup.exe

:done
echo Release build complete.
exit /b 0
