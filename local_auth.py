import os
import sqlite3
import time
from dataclasses import dataclass

from werkzeug.security import check_password_hash, generate_password_hash


@dataclass(frozen=True)
class AuthUser:
    email: str
    created_at: int


class LocalAuth:
    def __init__(self, db_path: str):
        self.db_path = db_path
        self._init_db()

    def _connect(self) -> sqlite3.Connection:
        conn = sqlite3.connect(self.db_path)
        conn.row_factory = sqlite3.Row
        return conn

    def _init_db(self) -> None:
        db_dir = os.path.dirname(self.db_path)
        if db_dir:
            os.makedirs(db_dir, exist_ok=True)

        with self._connect() as conn:
            conn.execute(
                """
                CREATE TABLE IF NOT EXISTS users (
                    email TEXT PRIMARY KEY,
                    password_hash TEXT NOT NULL,
                    created_at INTEGER NOT NULL
                )
                """
            )
            conn.commit()

    @staticmethod
    def normalize_email(email: str) -> str:
        return (email or "").strip().lower()

    def register(self, email: str, password: str) -> AuthUser:
        email_n = self.normalize_email(email)
        password = password or ""
        if not email_n:
            raise ValueError("Email is required.")
        if not password:
            raise ValueError("Password is required.")
        if len(password) < 8:
            raise ValueError("Password must be at least 8 characters.")

        with self._connect() as conn:
            cur = conn.execute("SELECT email FROM users WHERE email = ?", (email_n,))
            if cur.fetchone():
                raise ValueError("An account with this email already exists.")

            password_hash = generate_password_hash(password, method="pbkdf2:sha256", salt_length=16)
            created_at = int(time.time())
            conn.execute(
                "INSERT INTO users (email, password_hash, created_at) VALUES (?, ?, ?)",
                (email_n, password_hash, created_at),
            )
            conn.commit()

        return AuthUser(email=email_n, created_at=created_at)

    def login(self, email: str, password: str) -> AuthUser:
        email_n = self.normalize_email(email)
        password = password or ""
        if not email_n or not password:
            raise ValueError("Email and password are required.")

        with self._connect() as conn:
            row = conn.execute("SELECT email, password_hash, created_at FROM users WHERE email = ?", (email_n,)).fetchone()
            if not row:
                raise ValueError("Invalid email or password.")
            if not check_password_hash(row["password_hash"], password):
                raise ValueError("Invalid email or password.")

            return AuthUser(email=row["email"], created_at=row["created_at"])

