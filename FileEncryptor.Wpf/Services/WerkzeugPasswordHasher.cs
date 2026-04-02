using System.Security.Cryptography;
using System.Text;

namespace FileEncryptor.Wpf.Services;

/// <summary>
/// Compatible with Werkzeug <c>generate_password_hash(..., method="pbkdf2:sha256")</c> / <c>check_password_hash</c>.
/// </summary>
public static class WerkzeugPasswordHasher
{
    private const string SaltChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public static string GeneratePasswordHash(string password)
    {
        if (password is null)
            throw new ArgumentNullException(nameof(password));

        var salt = GenSalt(16);
        var (hex, actualMethod) = HashInternal("pbkdf2:sha256", salt, password);
        return $"{actualMethod}${salt}${hex}";
    }

    public static bool CheckPasswordHash(string? pwhash, string password)
    {
        if (string.IsNullOrEmpty(pwhash) || password is null)
            return false;

        string[] parts;
        try
        {
            parts = pwhash.Split('$', 3);
        }
        catch
        {
            return false;
        }

        if (parts.Length != 3)
            return false;

        var methodSpec = parts[0];
        var salt = parts[1];
        var expectedHex = parts[2];

        string actualHex;
        try
        {
            (actualHex, _) = HashInternal(methodSpec, salt, password);
        }
        catch
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actualHex),
            Encoding.UTF8.GetBytes(expectedHex));
    }

    private static string GenSalt(int length)
    {
        if (length <= 0)
            throw new ArgumentOutOfRangeException(nameof(length));

        using var rnd = RandomNumberGenerator.Create();
        var buf = new byte[length];
        rnd.GetBytes(buf);
        var sb = new StringBuilder(length);
        for (var i = 0; i < length; i++)
            sb.Append(SaltChars[buf[i] % SaltChars.Length]);
        return sb.ToString();
    }

    /// <summary>
    /// Mirrors werkzeug.security._hash_internal for pbkdf2.
    /// </summary>
    private static (string Hex, string ActualMethod) HashInternal(string methodSpec, string salt, string password)
    {
        var segments = methodSpec.Split(':');
        if (segments.Length < 1 || segments[0] != "pbkdf2")
            throw new FormatException("Only pbkdf2 hashes are supported.");

        string hashName;
        int iterations;

        if (segments.Length == 1)
        {
            hashName = "sha256";
            iterations = 1_000_000;
        }
        else if (segments.Length == 2)
        {
            hashName = segments[1];
            iterations = 1_000_000;
        }
        else if (segments.Length == 3)
        {
            hashName = segments[1];
            iterations = int.Parse(segments[2]);
        }
        else
            throw new FormatException("Invalid pbkdf2 method.");

        var passwordBytes = Encoding.UTF8.GetBytes(password);
        var saltBytes = Encoding.UTF8.GetBytes(salt);
        var dkLen = GetHashDigestLength(hashName);
        var derived = Pbkdf2(passwordBytes, saltBytes, hashName, iterations, dkLen);
        var hex = Convert.ToHexString(derived).ToLowerInvariant();
        var actualMethod = $"pbkdf2:{hashName}:{iterations}";
        return (hex, actualMethod);
    }

    private static int GetHashDigestLength(string hashName)
    {
        return hashName.ToLowerInvariant() switch
        {
            "sha256" => 32,
            "sha384" => 48,
            "sha512" => 64,
            _ => throw new NotSupportedException($"Hash '{hashName}' is not supported."),
        };
    }

    private static byte[] Pbkdf2(byte[] password, byte[] salt, string hashName, int iterations, int dkLen)
    {
        var algo = hashName.ToLowerInvariant() switch
        {
            "sha256" => HashAlgorithmName.SHA256,
            "sha384" => HashAlgorithmName.SHA384,
            "sha512" => HashAlgorithmName.SHA512,
            _ => throw new NotSupportedException($"PBKDF2 hash '{hashName}' is not supported."),
        };

        return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, algo, dkLen);
    }
}
