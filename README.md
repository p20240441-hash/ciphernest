# File Encryptor Dashboard (MVP + Login)

This project is a local web dashboard for encrypting and decrypting files using a key/password.

## Features

- Encrypt any uploaded file and download as `.enc`
- Decrypt previously encrypted `.enc` files with the same key
- AES-256-GCM encryption (authenticated encryption)
- PBKDF2 key derivation with per-file random salt
- Local encryption/decryption with dashboard UI
- Sign-in required before encrypt/decrypt (email/password or Google OAuth)

## Security Notes

- The key/password is used only in memory for each request.
- Uploads are handled in-memory (no plaintext temporary files written to disk).
- The app runs with a hardened local WSGI server (not Flask dev server).
- A per-run security token is required for encrypt/decrypt requests to reduce accidental/local abuse.
- User auth is local-only (SQLite); encryption/decryption always stays local.
- Use strong keys/passwords (minimum 12+ characters recommended).

## Local Accounts (No Hosting)

- This build does not require any external server for login.
- User accounts are stored locally in SQLite on the machine.

## Quick Start (Development)

1. Create and activate a Python virtual environment (for the local app).
2. Install local dependencies:

```bash
pip install -r requirements.txt
```

3. Run the local app:

```bash
python app.py
```

5. Open browser:

```text
http://127.0.0.1:5000
```

## Login Setup (Email + Password)

- Register an email/password in the app.
- Passwords are hashed locally (never stored in plaintext).

## Google Login Setup

- In local-only mode, Google sign-in is disabled by default.

## Encryption Format

Encrypted output contains a custom binary header followed by AES-GCM ciphertext.

Header fields:
- magic (`ENCAPP1\0`)
- version (`1`)
- random salt (16 bytes)
- random nonce/IV (12 bytes)
- original extension length + extension bytes

This allows decryption logic to validate file format and restore extension metadata.

## Build Windows Executable

Create isolated build environment (recommended):

```bash
python -m venv .venv
.\.venv\Scripts\python -m pip install --upgrade pip
.\.venv\Scripts\pip install -r requirements.txt pyinstaller
```

Create executable:

```bash
.\.venv\Scripts\pyinstaller --noconfirm --clean --onefile --name file-encryptor --add-data "templates;templates" --add-data "static;static" app.py
```

Executable output:
- `dist/file-encryptor.exe`

### Optional Branding Metadata

- Edit `version_info.txt` to set:
  - Company name
  - Product name
  - File/Product version
- Place icon at `assets/app.ico` to embed icon in executable.

## Create Commercial-style Installer (Windows)

Use a Windows installer builder such as Inno Setup or NSIS.

Recommended Inno Setup flow:
1. Install Inno Setup.
2. Use the included `installer.iss` script.
3. Open `installer.iss` in Inno Setup and click **Build**.
4. Installer output will be created in `installer-dist/FileEncryptorSetup.exe`.
5. Edit `AppPublisher`, URLs, and `AppVersion` in `installer.iss`.

You can also code-sign the installer for better user trust.

## One-command Release Build

Use:

```bat
build_release.bat
```

What it does:
- Creates/uses `.venv`
- Installs dependencies + PyInstaller
- Builds `dist/file-encryptor.exe`
- Uses executable metadata from `version_info.txt`
- Embeds icon if `assets/app.ico` exists
- Builds installer if Inno Setup (`iscc`) is available in PATH

## Current MVP Limits

- Large files are loaded into memory in this version.
- No multi-user account system.
- No cloud job queue/storage integration.

For production, add streaming encryption, audit logs, digital signatures, and update checks.
