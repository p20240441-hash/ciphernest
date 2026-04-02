import os
import struct
from pathlib import Path
from typing import Tuple

from cryptography.exceptions import InvalidTag
from cryptography.hazmat.primitives import hashes
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from cryptography.hazmat.primitives.kdf.pbkdf2 import PBKDF2HMAC


MAGIC = b"ENCAPP1\0"
VERSION = 1
SALT_LEN = 16
NONCE_LEN = 12
PBKDF2_ITERATIONS = 600_000
KEY_LEN = 32  # AES-256


class CryptoError(Exception):
    pass


def _derive_key(password: str, salt: bytes) -> bytes:
    if not password:
        raise CryptoError("Key/password cannot be empty.")

    kdf = PBKDF2HMAC(
        algorithm=hashes.SHA256(),
        length=KEY_LEN,
        salt=salt,
        iterations=PBKDF2_ITERATIONS,
    )
    return kdf.derive(password.encode("utf-8"))


def _build_header(salt: bytes, nonce: bytes, original_suffix: str) -> bytes:
    suffix_bytes = original_suffix.encode("utf-8")
    if len(suffix_bytes) > 65535:
        raise CryptoError("Original extension is too long.")

    return b"".join(
        [
            MAGIC,
            struct.pack("!B", VERSION),
            salt,
            nonce,
            struct.pack("!H", len(suffix_bytes)),
            suffix_bytes,
        ]
    )


def _parse_header(payload: bytes) -> tuple[bytes, bytes, str, bytes]:
    base_len = len(MAGIC) + 1 + SALT_LEN + NONCE_LEN + 2
    if len(payload) < base_len:
        raise CryptoError("Encrypted file is too short.")

    cursor = 0
    magic = payload[cursor : cursor + len(MAGIC)]
    cursor += len(MAGIC)
    if magic != MAGIC:
        raise CryptoError("Invalid file format (magic header mismatch).")

    version = payload[cursor]
    cursor += 1
    if version != VERSION:
        raise CryptoError("Unsupported encrypted file version.")

    salt = payload[cursor : cursor + SALT_LEN]
    cursor += SALT_LEN
    nonce = payload[cursor : cursor + NONCE_LEN]
    cursor += NONCE_LEN

    (suffix_len,) = struct.unpack("!H", payload[cursor : cursor + 2])
    cursor += 2
    if len(payload) < cursor + suffix_len:
        raise CryptoError("Corrupted encrypted header.")

    suffix_bytes = payload[cursor : cursor + suffix_len]
    cursor += suffix_len
    ciphertext = payload[cursor:]

    try:
        suffix = suffix_bytes.decode("utf-8")
    except UnicodeDecodeError as exc:
        raise CryptoError("Corrupted extension metadata in encrypted file.") from exc

    if not ciphertext:
        raise CryptoError("Encrypted payload is empty.")

    return salt, nonce, suffix, ciphertext


def encrypt_file(input_path: str, password: str, output_path: str | None = None) -> str:
    source = Path(input_path)
    if not source.exists():
        raise CryptoError("Input file does not exist.")
    if not source.is_file():
        raise CryptoError("Input path must be a file.")

    data = source.read_bytes()
    encrypted_blob = encrypt_bytes(data, password, source.suffix)

    if output_path is None:
        output_path = str(source.with_suffix(source.suffix + ".enc"))

    out = Path(output_path)
    out.write_bytes(encrypted_blob)
    return str(out)


def encrypt_bytes(data: bytes, password: str, original_suffix: str) -> bytes:
    """
    Encrypt raw bytes and return the complete encrypted blob (header + ciphertext).

    original_suffix should be like ".pdf" (or empty string). The suffix is stored in the header.
    """
    if not isinstance(data, (bytes, bytearray)):
        raise CryptoError("Input data must be bytes.")

    salt = os.urandom(SALT_LEN)
    nonce = os.urandom(NONCE_LEN)
    key = _derive_key(password, salt)

    aes = AESGCM(key)
    ciphertext = aes.encrypt(nonce, data, None)

    header = _build_header(salt, nonce, original_suffix or "")
    return header + ciphertext


def decrypt_file(input_path: str, password: str, output_path: str | None = None) -> str:
    source = Path(input_path)
    if not source.exists():
        raise CryptoError("Input file does not exist.")
    if not source.is_file():
        raise CryptoError("Input path must be a file.")

    payload = source.read_bytes()
    plaintext, _suffix = decrypt_bytes(payload, password)

    if output_path is None:
        stem = source.name[:-4] if source.name.endswith(".enc") else source.stem
        # Use the decrypted extension for output naming.
        output_name = f"{stem}{_suffix}" if _suffix else stem
        output_path = str(source.with_name(output_name))

    out = Path(output_path)
    out.write_bytes(plaintext)
    return str(out)


def decrypt_bytes(enc_blob: bytes, password: str) -> Tuple[bytes, str]:
    """
    Decrypt an encrypted blob and return (plaintext_bytes, original_extension_suffix).
    """
    if not isinstance(enc_blob, (bytes, bytearray)):
        raise CryptoError("Encrypted payload must be bytes.")
    salt, nonce, suffix, ciphertext = _parse_header(enc_blob)
    key = _derive_key(password, salt)

    aes = AESGCM(key)
    try:
        plaintext = aes.decrypt(nonce, ciphertext, None)
    except InvalidTag as exc:
        raise CryptoError("Invalid key or corrupted file.") from exc

    return plaintext, suffix
