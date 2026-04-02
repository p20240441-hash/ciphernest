using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Parameters;

namespace FileEncryptor.Wpf.Services;

public sealed class CryptoException : Exception
{
    public CryptoException(string message) : base(message) { }
    public CryptoException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// ENCAPP1 container: magic + version byte + salt + nonce/IV + UTF-8 suffix + ciphertext (+ MAC where applicable).
/// v1 matches Python <c>crypto_utils.py</c> (PBKDF2 600k, AES-256-GCM).
/// </summary>
public static class CryptoService
{
    private static ReadOnlySpan<byte> Magic => "ENCAPP1\0"u8;

    private const int SaltLen = 16;
    private const int KeyLen = 32;
    private const int GcmTagLen = 16;
    private const int ChaChaNonceLen = 12;
    private const int ChaChaTagLen = 16;
    private const int AesIvLen = 16;
    private const int HmacLen = 32;

    private const int Pbkdf2_600k = 600_000;
    private const int Pbkdf2_1m = 1_000_000;

    public const string FormatEncapp1 = "encapp1";
    public const string FormatEncappPbkdf2_1m = "encapp_pbkdf2_1m";
    public const string FormatChacha20 = "chacha20_poly1305";
    public const string FormatAesCbcHmac = "aes_cbc_hmac";
    public const string FormatChachaPbkdf2_1m = "chacha20_pbkdf2_1m";

    public static byte[] EncryptBytes(ReadOnlySpan<byte> data, string password, string originalSuffix) =>
        EncryptBytes(data, password, originalSuffix, FormatEncapp1);

    public static byte[] EncryptBytes(ReadOnlySpan<byte> data, string password, string originalSuffix, string formatTag)
    {
        if (password is null || password.Length == 0)
            throw new CryptoException("Key/password cannot be empty.");

        var version = FormatTagToVersion(formatTag);
        var suffixBytes = Encoding.UTF8.GetBytes(originalSuffix ?? "");
        if (suffixBytes.Length > 65535)
            throw new CryptoException("Original extension is too long.");

        var salt = RandomNumberGenerator.GetBytes(SaltLen);
        var plain = data.ToArray();

        return version switch
        {
            1 => EncryptV1AesGcm(plain, password, salt, suffixBytes, Pbkdf2_600k, 1),
            2 => EncryptV1AesGcm(plain, password, salt, suffixBytes, Pbkdf2_1m, 2),
            3 => EncryptV3ChaCha(plain, password, salt, suffixBytes, Pbkdf2_600k, 3),
            4 => EncryptV4AesCbcHmac(plain, password, salt, suffixBytes),
            5 => EncryptV3ChaCha(plain, password, salt, suffixBytes, Pbkdf2_1m, 5),
            _ => throw new CryptoException("Unsupported encryption type."),
        };
    }

    public static (byte[] Plaintext, string Suffix) DecryptBytes(ReadOnlySpan<byte> encBlob, string password)
    {
        if (password is null || password.Length == 0)
            throw new CryptoException("Key/password cannot be empty.");

        var payload = encBlob.ToArray();
        var (version, salt, nonceOrIv, suffix, body) = ParseHeader(payload);

        return version switch
        {
            1 => DecryptAesGcm(salt, nonceOrIv, suffix, body, password, Pbkdf2_600k),
            2 => DecryptAesGcm(salt, nonceOrIv, suffix, body, password, Pbkdf2_1m),
            3 => DecryptChaCha(salt, nonceOrIv, suffix, body, password, Pbkdf2_600k),
            4 => DecryptAesCbcHmac(salt, nonceOrIv, suffix, body, password),
            5 => DecryptChaCha(salt, nonceOrIv, suffix, body, password, Pbkdf2_1m),
            _ => throw new CryptoException("Unsupported encrypted file version."),
        };
    }

    public static string EncryptFile(string inputPath, string password, string? outputPath) =>
        EncryptFile(inputPath, password, outputPath, FormatEncapp1);

    public static string EncryptFile(string inputPath, string password, string? outputPath, string formatTag)
    {
        var data = File.ReadAllBytes(inputPath);
        var ext = Path.GetExtension(inputPath);
        var blob = EncryptBytes(data, password, ext, formatTag);
        var name = Path.GetFileName(inputPath);
        var outPath = outputPath ?? Path.Combine(
            Path.GetDirectoryName(inputPath) ?? ".",
            Path.GetFileNameWithoutExtension(name) + Path.GetExtension(name) + ".enc");
        File.WriteAllBytes(outPath, blob);
        return outPath;
    }

    public static string ReadOriginalSuffixFromEncryptedFile(string path)
    {
        using var fs = File.OpenRead(path);
        var buf = new byte[64 * 1024];
        var n = fs.Read(buf);
        return ReadOriginalSuffixFromHeader(buf.AsSpan(0, n));
    }

    public static string ReadOriginalSuffixFromHeader(ReadOnlySpan<byte> span)
    {
        if (span.Length < Magic.Length + 1 + SaltLen + 2)
            throw new CryptoException("Encrypted file is too short.");

        if (!span.Slice(0, Magic.Length).SequenceEqual(Magic))
            throw new CryptoException("Invalid file format (magic header mismatch).");

        var version = span[Magic.Length];
        var nonceLen = GetNonceOrIvLength(version);
        var cursor = Magic.Length + 1 + SaltLen + nonceLen;
        if (span.Length < cursor + 2)
            throw new CryptoException("Encrypted file is too short.");

        var suffixLen = BinaryPrimitives.ReadUInt16BigEndian(span.Slice(cursor, 2));
        cursor += 2;
        if (span.Length < cursor + suffixLen)
            throw new CryptoException("Corrupted encrypted header.");

        try
        {
            return Encoding.UTF8.GetString(span.Slice(cursor, suffixLen));
        }
        catch
        {
            throw new CryptoException("Corrupted extension metadata in encrypted file.");
        }
    }

    public static string DecryptFile(string inputPath, string password, string? outputPath)
    {
        var payload = File.ReadAllBytes(inputPath);
        var (plain, suffix) = DecryptBytes(payload, password);

        string destination;
        if (outputPath is null)
        {
            var name = Path.GetFileName(inputPath);
            string stem;
            if (name.EndsWith(".enc", StringComparison.OrdinalIgnoreCase))
                stem = name[..^4];
            else
                stem = Path.GetFileNameWithoutExtension(inputPath);

            var outputName = string.IsNullOrEmpty(suffix) ? stem : stem + suffix;
            destination = Path.Combine(Path.GetDirectoryName(inputPath) ?? ".", outputName);
        }
        else
        {
            destination = outputPath;
        }

        File.WriteAllBytes(destination, plain);
        return destination;
    }

    private static byte FormatTagToVersion(string tag) => tag switch
    {
        FormatEncapp1 => 1,
        FormatEncappPbkdf2_1m => 2,
        FormatChacha20 => 3,
        FormatAesCbcHmac => 4,
        FormatChachaPbkdf2_1m => 5,
        _ => throw new CryptoException("Unknown encryption type."),
    };

    private static int GetNonceOrIvLength(byte version) => version switch
    {
        1 or 2 or 3 or 5 => ChaChaNonceLen,
        4 => AesIvLen,
        _ => throw new CryptoException("Unsupported encrypted file version."),
    };

    private static byte[] EncryptV1AesGcm(byte[] plain, string password, byte[] salt, byte[] suffixBytes, int iterations, byte headerVersion)
    {
        var nonce = RandomNumberGenerator.GetBytes(ChaChaNonceLen);
        var key = DeriveKey(password, salt, iterations, KeyLen);
        var header = BuildHeader(headerVersion, salt, nonce, suffixBytes);
        var cipherLen = plain.Length;
        var ciphertext = new byte[cipherLen];
        var tag = new byte[GcmTagLen];
        using (var aes = new AesGcm(key, GcmTagLen))
        {
            aes.Encrypt(nonce, plain, ciphertext, tag);
        }

        var outBuf = new byte[header.Length + cipherLen + GcmTagLen];
        header.CopyTo(outBuf.AsSpan(0));
        var off = header.Length;
        Buffer.BlockCopy(ciphertext, 0, outBuf, off, cipherLen);
        Buffer.BlockCopy(tag, 0, outBuf, off + cipherLen, GcmTagLen);
        return outBuf;
    }

    private static byte[] EncryptV3ChaCha(byte[] plain, string password, byte[] salt, byte[] suffixBytes, int iterations, byte headerVersion)
    {
        var nonce = RandomNumberGenerator.GetBytes(ChaChaNonceLen);
        var key = DeriveKey(password, salt, iterations, KeyLen);
        var header = BuildHeader(headerVersion, salt, nonce, suffixBytes);

        var combined = ChaChaPoly1305Encrypt(key, nonce, plain);

        var outBuf = new byte[header.Length + combined.Length];
        header.CopyTo(outBuf.AsSpan(0));
        Buffer.BlockCopy(combined, 0, outBuf, header.Length, combined.Length);
        return outBuf;
    }

    private static byte[] EncryptV4AesCbcHmac(byte[] plain, string password, byte[] salt, byte[] suffixBytes)
    {
        var iv = RandomNumberGenerator.GetBytes(AesIvLen);
        var keys = DeriveKey(password, salt, Pbkdf2_600k, 64);
        var aesKey = keys.AsSpan(0, 32).ToArray();
        var hmacKey = keys.AsSpan(32, 32).ToArray();

        byte[] cipher;
        using (var aes = Aes.Create())
        {
            aes.Key = aesKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var enc = aes.CreateEncryptor();
            cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
        }

        var mac = HmacSha256(hmacKey, Concat(iv, cipher));
        var header = BuildHeader(4, salt, iv, suffixBytes);

        var outBuf = new byte[header.Length + cipher.Length + HmacLen];
        header.CopyTo(outBuf.AsSpan(0));
        var off = header.Length;
        Buffer.BlockCopy(cipher, 0, outBuf, off, cipher.Length);
        Buffer.BlockCopy(mac, 0, outBuf, off + cipher.Length, HmacLen);
        return outBuf;
    }

    private static (byte Version, byte[] Salt, byte[] NonceOrIv, string Suffix, byte[] Body) ParseHeader(byte[] payload)
    {
        if (payload.Length < Magic.Length + 1 + SaltLen + 2)
            throw new CryptoException("Encrypted file is too short.");

        if (!payload.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new CryptoException("Invalid file format (magic header mismatch).");

        var cursor = Magic.Length;
        var version = payload[cursor++];
        var nonceLen = GetNonceOrIvLength(version);

        var salt = new byte[SaltLen];
        Buffer.BlockCopy(payload, cursor, salt, 0, SaltLen);
        cursor += SaltLen;

        var nonceOrIv = new byte[nonceLen];
        Buffer.BlockCopy(payload, cursor, nonceOrIv, 0, nonceLen);
        cursor += nonceLen;

        var suffixLen = BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(cursor, 2));
        cursor += 2;
        if (payload.Length < cursor + suffixLen)
            throw new CryptoException("Corrupted encrypted header.");

        var suffixBytes = new byte[suffixLen];
        Buffer.BlockCopy(payload, cursor, suffixBytes, 0, suffixLen);
        cursor += suffixLen;

        string suffix;
        try
        {
            suffix = Encoding.UTF8.GetString(suffixBytes);
        }
        catch
        {
            throw new CryptoException("Corrupted extension metadata in encrypted file.");
        }

        var body = new byte[payload.Length - cursor];
        Buffer.BlockCopy(payload, cursor, body, 0, body.Length);

        if (body.Length == 0)
            throw new CryptoException("Encrypted payload is empty.");

        return (version, salt, nonceOrIv, suffix, body);
    }

    private static byte[] BuildHeader(byte version, byte[] salt, byte[] nonceOrIv, byte[] suffixBytes)
    {
        var headerLen = Magic.Length + 1 + SaltLen + nonceOrIv.Length + 2 + suffixBytes.Length;
        var header = new byte[headerLen];
        Magic.CopyTo(header.AsSpan(0));
        header[Magic.Length] = version;
        Buffer.BlockCopy(salt, 0, header, Magic.Length + 1, SaltLen);
        Buffer.BlockCopy(nonceOrIv, 0, header, Magic.Length + 1 + SaltLen, nonceOrIv.Length);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(Magic.Length + 1 + SaltLen + nonceOrIv.Length), (ushort)suffixBytes.Length);
        Buffer.BlockCopy(suffixBytes, 0, header, Magic.Length + 1 + SaltLen + nonceOrIv.Length + 2, suffixBytes.Length);
        return header;
    }

    private static (byte[] Plaintext, string Suffix) DecryptAesGcm(
        byte[] salt, byte[] nonce, string suffix, byte[] body, string password, int iterations)
    {
        if (body.Length < GcmTagLen)
            throw new CryptoException("Encrypted payload is too short.");

        var key = DeriveKey(password, salt, iterations, KeyLen);
        var ctLen = body.Length - GcmTagLen;
        var ciphertext = new byte[ctLen];
        var tag = new byte[GcmTagLen];
        Buffer.BlockCopy(body, 0, ciphertext, 0, ctLen);
        Buffer.BlockCopy(body, ctLen, tag, 0, GcmTagLen);

        var plaintext = new byte[ctLen];
        try
        {
            using var aes = new AesGcm(key, GcmTagLen);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
        }
        catch (CryptographicException ex)
        {
            throw new CryptoException("Invalid key or corrupted file.", ex);
        }

        return (plaintext, suffix);
    }

    private static (byte[] Plaintext, string Suffix) DecryptChaCha(
        byte[] salt, byte[] nonce, string suffix, byte[] body, string password, int iterations)
    {
        if (body.Length < ChaChaTagLen)
            throw new CryptoException("Encrypted payload is too short.");

        var key = DeriveKey(password, salt, iterations, KeyLen);
        var ctLen = body.Length - ChaChaTagLen;
        var ciphertext = new byte[ctLen];
        var tag = new byte[ChaChaTagLen];
        Buffer.BlockCopy(body, 0, ciphertext, 0, ctLen);
        Buffer.BlockCopy(body, ctLen, tag, 0, ChaChaTagLen);

        byte[] plaintext;
        try
        {
            plaintext = ChaChaPoly1305Decrypt(key, nonce, ciphertext, tag);
        }
        catch (Exception ex)
        {
            throw new CryptoException("Invalid key or corrupted file.", ex);
        }

        return (plaintext, suffix);
    }

    private static (byte[] Plaintext, string Suffix) DecryptAesCbcHmac(
        byte[] salt, byte[] iv, string suffix, byte[] body, string password)
    {
        if (body.Length < HmacLen)
            throw new CryptoException("Encrypted payload is too short.");

        var keys = DeriveKey(password, salt, Pbkdf2_600k, 64);
        var aesKey = keys.AsSpan(0, 32).ToArray();
        var hmacKey = keys.AsSpan(32, 32).ToArray();

        var cipherLen = body.Length - HmacLen;
        var cipher = new byte[cipherLen];
        var mac = new byte[HmacLen];
        Buffer.BlockCopy(body, 0, cipher, 0, cipherLen);
        Buffer.BlockCopy(body, cipherLen, mac, 0, HmacLen);

        var expected = HmacSha256(hmacKey, Concat(iv, cipher));
        if (!CryptographicOperations.FixedTimeEquals(expected, mac))
            throw new CryptoException("Invalid key or corrupted file.");

        byte[] plain;
        using (var aes = Aes.Create())
        {
            aes.Key = aesKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var dec = aes.CreateDecryptor();
            plain = dec.TransformFinalBlock(cipher, 0, cipher.Length);
        }

        return (plain, suffix);
    }

    private static byte[] DeriveKey(string password, byte[] salt, int iterations, int dkLen) =>
        Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            dkLen);

    private static byte[] HmacSha256(byte[] key, byte[] data)
    {
        using var h = new HMACSHA256(key);
        return h.ComputeHash(data);
    }

    private static byte[] Concat(byte[] a, byte[] b)
    {
        var o = new byte[a.Length + b.Length];
        Buffer.BlockCopy(a, 0, o, 0, a.Length);
        Buffer.BlockCopy(b, 0, o, a.Length, b.Length);
        return o;
    }

    /// <summary>BouncyCastle ChaCha20-Poly1305 (RFC 8439, 12-byte nonce) — works on all Windows builds.</summary>
    private static byte[] ChaChaPoly1305Encrypt(byte[] key, byte[] nonce12, byte[] plaintext)
    {
        var cipher = new Org.BouncyCastle.Crypto.Modes.ChaCha20Poly1305();
        cipher.Init(true, new AeadParameters(new KeyParameter(key), 128, nonce12, null));
        var output = new byte[cipher.GetOutputSize(plaintext.Length)];
        var len = cipher.ProcessBytes(plaintext, 0, plaintext.Length, output, 0);
        len += cipher.DoFinal(output, len);
        if (len < output.Length)
        {
            var t = new byte[len];
            Buffer.BlockCopy(output, 0, t, 0, len);
            return t;
        }
        return output;
    }

    private static byte[] ChaChaPoly1305Decrypt(byte[] key, byte[] nonce12, byte[] ciphertext, byte[] tag)
    {
        var combined = new byte[ciphertext.Length + tag.Length];
        Buffer.BlockCopy(ciphertext, 0, combined, 0, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, combined, ciphertext.Length, tag.Length);

        var cipher = new Org.BouncyCastle.Crypto.Modes.ChaCha20Poly1305();
        cipher.Init(false, new AeadParameters(new KeyParameter(key), 128, nonce12, null));
        var output = new byte[cipher.GetOutputSize(combined.Length)];
        var len = cipher.ProcessBytes(combined, 0, combined.Length, output, 0);
        len += cipher.DoFinal(output, len);
        if (len < output.Length)
        {
            var t = new byte[len];
            Buffer.BlockCopy(output, 0, t, 0, len);
            return t;
        }
        return output;
    }
}
