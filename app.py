import os
import sys
import ipaddress
import secrets
from pathlib import Path
from io import BytesIO
import webbrowser
from flask import Flask, render_template, request, send_file, session
from local_auth import LocalAuth

from crypto_utils import CryptoError, decrypt_bytes, encrypt_bytes


def _resource_path(name: str) -> str:
    base_dir = Path(getattr(sys, "_MEIPASS", Path(__file__).resolve().parent))
    return str(base_dir / name)


app = Flask(
    __name__,
    template_folder=_resource_path("templates"),
    static_folder=_resource_path("static"),
)
app.config["MAX_CONTENT_LENGTH"] = 1024 * 1024 * 1024  # 1 GB
app.config["INSTANCE_TOKEN"] = secrets.token_urlsafe(32)
app.secret_key = os.environ.get("LOCAL_SESSION_SECRET") or secrets.token_urlsafe(32)

DB_PATH = os.environ.get("LOCAL_AUTH_DB_PATH") or str(
    Path(os.environ.get("APPDATA") or Path.cwd()) / "file-encryptor" / "accounts.db"
)
auth = LocalAuth(DB_PATH)


def _is_local_request() -> bool:
    # Flask/Werkzeug may provide IPv6 loopback; treat both as local.
    addr = request.remote_addr
    if not addr:
        return False
    try:
        return ipaddress.ip_address(addr).is_loopback
    except ValueError:
        return False


def _validate_instance_token() -> str | None:
    token = request.form.get("token", "")
    if not token or token != app.config.get("INSTANCE_TOKEN"):
        return "Security token missing or invalid. Please refresh the page and try again."
    return None

def _render_login_page(error: str | None = None, warning: str | None = None):
    return render_template("login.html", error=error, warning=warning, google_login_url=None)


@app.after_request
def _set_security_headers(response):
    # Avoid caching of uploaded content and derived results in browser/proxy caches.
    response.headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0"
    response.headers["Pragma"] = "no-cache"
    response.headers["X-Content-Type-Options"] = "nosniff"
    response.headers["X-Frame-Options"] = "DENY"
    return response


@app.route("/", methods=["GET"])
def index():
    if session.get("user_email"):
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
        )

    return _render_login_page()


@app.route("/logout", methods=["GET"])
def logout():
    session.pop("user_email", None)
    return _render_login_page(warning="Signed out.")


@app.route("/login/email", methods=["POST"])
def login_email():
    if not _is_local_request():
        return _render_login_page(error="Local-only access required.")

    email = (request.form.get("email") or "").strip().lower()
    password = request.form.get("password") or ""
    if not email or not password:
        return _render_login_page(error="Email and password are required.")

    try:
        user = auth.login(email, password)
    except ValueError as exc:
        return _render_login_page(error=str(exc))

    session["user_email"] = user.email
    return index()


@app.route("/register", methods=["POST"])
def register():
    if not _is_local_request():
        return _render_login_page(error="Local-only access required.")

    email = (request.form.get("email") or "").strip().lower()
    password = request.form.get("password") or ""
    if not email or not password:
        return _render_login_page(error="Email and password are required.")

    try:
        user = auth.register(email, password)
    except ValueError as exc:
        return _render_login_page(error=str(exc))

    # Auto-login after registration.
    session["user_email"] = user.email
    return index()


@app.route("/oauth/callback", methods=["GET"])
def oauth_callback():
    return "Google OAuth is disabled in local-only mode.", 400


@app.route("/encrypt", methods=["POST"])
def encrypt_route():
    if not _is_local_request():
        return _render_login_page(error="Local-only access required.")

    # Enforce login before allowing encryption.
    if not session.get("user_email"):
        return _render_login_page(error="Please sign in first.")

    token_error = _validate_instance_token()
    if token_error:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error=token_error,
        )

    uploaded = request.files.get("file")
    key = request.form.get("key", "")
    if not uploaded or not uploaded.filename:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error="Please choose a file to encrypt.",
        )
    if not key:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error="Please enter a key/password.",
        )

    file_bytes = uploaded.read()
    original_suffix = Path(uploaded.filename).suffix
    download_name = f"{Path(uploaded.filename).name}.enc"

    try:
        encrypted_blob = encrypt_bytes(file_bytes, key, original_suffix)
    except CryptoError as exc:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error=str(exc),
        )
    except Exception:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error="Unexpected encryption error.",
        )

    return send_file(
        BytesIO(encrypted_blob),
        as_attachment=True,
        download_name=download_name,
        mimetype="application/octet-stream",
    )


@app.route("/decrypt", methods=["POST"])
def decrypt_route():
    if not _is_local_request():
        return _render_login_page(error="Local-only access required.")

    # Enforce login before allowing decryption.
    if not session.get("user_email"):
        return _render_login_page(error="Please sign in first.")

    token_error = _validate_instance_token()
    if token_error:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error=token_error,
        )

    uploaded = request.files.get("file")
    key = request.form.get("key", "")
    if not uploaded or not uploaded.filename:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error="Please choose a file to decrypt.",
        )
    if not key:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error="Please enter a key/password.",
        )

    file_bytes = uploaded.read()

    try:
        plaintext, _suffix = decrypt_bytes(file_bytes, key)
    except CryptoError as exc:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error=str(exc),
        )
    except Exception:
        return render_template(
            "dashboard.html",
            user_email=session.get("user_email") or "user",
            instance_token=app.config["INSTANCE_TOKEN"],
            error="Unexpected decryption error.",
        )

    download_name = _suggest_decrypted_name(uploaded.filename)

    return send_file(
        BytesIO(plaintext),
        as_attachment=True,
        download_name=download_name,
        mimetype="application/octet-stream",
    )


def _suggest_decrypted_name(upload_name: str) -> str:
    safe_name = Path(upload_name).name
    if safe_name.endswith(".enc"):
        return safe_name[:-4] or "decrypted_file"
    return f"{safe_name}.decrypted"


if __name__ == "__main__":
    port = int(os.environ.get("PORT", "5000"))
    # Run with a production WSGI server instead of Flask's dev server.
    # PyInstaller bundles this dependency for your offline distribution.
    from waitress import serve  # type: ignore[import-not-found]
    # Open browser automatically for smoother UX.
    try:
        webbrowser.open(f"http://127.0.0.1:{port}/", new=1, autoraise=True)
    except Exception:
        pass
    serve(app, host="127.0.0.1", port=port, threads=4)
