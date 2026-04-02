import os
import secrets
import time
from urllib.parse import quote

from dotenv import load_dotenv
from flask import Flask, jsonify, redirect, request
from flask_sqlalchemy import SQLAlchemy
from werkzeug.security import check_password_hash, generate_password_hash

from authlib.integrations.flask_client import OAuth

load_dotenv()

app = Flask(__name__)

app.config["SQLALCHEMY_DATABASE_URI"] = os.environ.get("DATABASE_URL", "sqlite:///auth_server.db")
app.config["SQLALCHEMY_TRACK_MODIFICATIONS"] = False
app.config["JWT_SECRET"] = os.environ.get("JWT_SECRET", "")
app.config["AUTH_SERVER_PUBLIC_BASE_URL"] = os.environ.get(
    "AUTH_SERVER_PUBLIC_BASE_URL", "http://127.0.0.1:8000"
)

db = SQLAlchemy(app)

oauth = OAuth(app)


@app.errorhandler(Exception)
def _handle_uncaught_error(exc: Exception):
    # For MVP/debugging. In production, do not expose exception details.
    return jsonify({"error": "server_error", "detail": str(exc)}), 500


class User(db.Model):
    id = db.Column(db.Integer, primary_key=True)
    email = db.Column(db.String(255), unique=True, nullable=False, index=True)
    password_hash = db.Column(db.String(512), nullable=True)
    google_sub = db.Column(db.String(255), unique=True, nullable=True)
    created_at = db.Column(db.Integer, nullable=False, default=lambda: int(time.time()))
    last_login_at = db.Column(db.Integer, nullable=True)


class AuthToken(db.Model):
    token = db.Column(db.String(512), primary_key=True)
    email = db.Column(db.String(255), nullable=False)
    expires_at = db.Column(db.Integer, nullable=False)


def _require_env(name: str) -> str:
    v = os.environ.get(name) or ""
    if not v:
        raise RuntimeError(f"Missing required env var: {name}")
    return v


def _issue_auth_token(user: User) -> str:
    exp_seconds = 60 * 60 * 6  # 6 hours
    token = secrets.token_urlsafe(32)
    expires_at = int(time.time() + exp_seconds)
    db.session.add(AuthToken(token=token, email=user.email, expires_at=expires_at))
    db.session.commit()
    return token


def _get_bearer_token() -> str | None:
    auth = request.headers.get("Authorization") or ""
    if auth.lower().startswith("bearer "):
        return auth[7:].strip()
    return None


@app.post("/api/register")
def register():
    data = request.get_json(force=True) or {}
    email = (data.get("email") or "").strip().lower()
    password = data.get("password") or ""
    if not email or not password:
        return jsonify({"error": "email and password are required"}), 400
    if len(password) < 8:
        return jsonify({"error": "Password must be at least 8 characters."}), 400

    existing = User.query.filter_by(email=email).first()
    if existing:
        return jsonify({"error": "An account with this email already exists."}), 409

    password_hash = generate_password_hash(password, method="pbkdf2:sha256", salt_length=16)
    user = User(email=email, password_hash=password_hash)
    db.session.add(user)
    db.session.commit()
    return jsonify({"message": "created"}), 201


@app.post("/api/login")
def login():
    data = request.get_json(force=True) or {}
    email = (data.get("email") or "").strip().lower()
    password = data.get("password") or ""
    if not email or not password:
        return jsonify({"error": "email and password are required"}), 400

    user = User.query.filter_by(email=email).first()
    if not user or not user.password_hash:
        return jsonify({"error": "Invalid email or password."}), 401

    if not check_password_hash(user.password_hash, password):
        return jsonify({"error": "Invalid email or password."}), 401

    user.last_login_at = int(time.time())
    db.session.commit()
    token = _issue_auth_token(user)
    return jsonify({"token": token, "email": user.email})


@app.get("/api/validate")
def validate():
    try:
        token = _get_bearer_token() or ""
        if not token:
            return jsonify({"error": "Missing bearer token"}), 401

        rec = AuthToken.query.filter_by(token=token).first()
        if not rec or rec.expires_at < int(time.time()):
            return jsonify({"error": "Invalid or expired token"}), 401

        return jsonify({"email": rec.email})
    except BaseException as exc:
        return jsonify({"error": "validate_failed", "detail": str(exc)}), 500


# Simple in-memory mapping for MVP.
# Production should store state securely with TTL (e.g., Redis).
google_state_redirect_to: dict[str, tuple[str, float]] = {}
GOOGLE_CALLBACK_PATH = "/api/google/callback"


def _configure_google_oauth():
    client_id = os.environ.get("GOOGLE_CLIENT_ID") or ""
    client_secret = os.environ.get("GOOGLE_CLIENT_SECRET") or ""
    if not client_id or not client_secret:
        return

    # Authlib OAuth registration.
    oauth.register(
        name="google",
        client_id=client_id,
        client_secret=client_secret,
        server_metadata_url="https://accounts.google.com/.well-known/openid-configuration",
        client_kwargs={"scope": "openid email profile"},
    )


_configure_google_oauth()


@app.get("/api/google/login")
def google_login():
    if not (os.environ.get("GOOGLE_CLIENT_ID") and os.environ.get("GOOGLE_CLIENT_SECRET")):
        return jsonify({"error": "Google OAuth not configured on this server."}), 500

    redirect_to = request.args.get("redirect_to") or ""
    if not redirect_to:
        return jsonify({"error": "Missing redirect_to parameter."}), 400

    # State links the Google login to the desired local redirect target.
    state = secrets.token_urlsafe(24)
    google_state_redirect_to[state] = (redirect_to, time.time())

    redirect_uri = f"{app.config['AUTH_SERVER_PUBLIC_BASE_URL']}{GOOGLE_CALLBACK_PATH}"
    return oauth.google.authorize_redirect(
        redirect_uri=redirect_uri,
        state=state,
    )


@app.get(GOOGLE_CALLBACK_PATH)
def google_callback():
    if not (os.environ.get("GOOGLE_CLIENT_ID") and os.environ.get("GOOGLE_CLIENT_SECRET")):
        return jsonify({"error": "Google OAuth not configured on this server."}), 500

    state = request.args.get("state") or ""
    stored = google_state_redirect_to.get(state)
    if not stored:
        return jsonify({"error": "Invalid OAuth state (missing mapping)."}), 400

    redirect_to, created_at = stored

    # TTL cleanup (best-effort).
    if time.time() - created_at > 600:
        google_state_redirect_to.pop(state, None)
        return jsonify({"error": "OAuth state expired."}), 400

    # Exchange code for tokens and fetch user info.
    token = oauth.google.authorize_access_token()
    userinfo = oauth.google.get("userinfo").json()

    email = (userinfo.get("email") or "").strip().lower()
    google_sub = userinfo.get("sub") or userinfo.get("id") or ""
    if not email or not google_sub:
        return jsonify({"error": "Could not read Google account email/sub."}), 400

    user = User.query.filter_by(google_sub=google_sub).first()
    if not user:
        user = User.query.filter_by(email=email).first()

    if not user:
        user = User(email=email, google_sub=google_sub, password_hash=None)
        db.session.add(user)
    else:
        user.google_sub = google_sub

    user.last_login_at = int(time.time())
    db.session.commit()

    auth_token = _issue_auth_token(user)
    google_state_redirect_to.pop(state, None)

    # Redirect back to local app with the JWT token.
    sep = "&" if ("?" in redirect_to) else "?"
    return redirect(f"{redirect_to}{sep}token={quote(auth_token)}")


def init_db_if_needed():
    with app.app_context():
        db.create_all()


if __name__ == "__main__":
    init_db_if_needed()
    port = int(os.environ.get("PORT", "8000"))
    # Bind publicly because it's a cloud auth server.
    app.run(host="0.0.0.0", port=port, debug=False)

