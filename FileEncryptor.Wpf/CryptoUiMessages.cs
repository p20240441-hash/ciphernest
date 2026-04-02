using System.IO;
using System.Security.Cryptography;
using FileEncryptor.Wpf.Services;

namespace FileEncryptor.Wpf;

internal static class CryptoUiMessages
{
    public static string Format(Exception ex)
    {
        if (ex is CryptoException crypto)
            return crypto.Message;

        if (ex is CryptographicException)
            return "Wrong key or the file may be corrupted.";

        if (ex is UnauthorizedAccessException)
            return "Access denied. Try another folder or check file permissions.";

        if (ex is IOException io)
            return $"Could not read or write the file: {io.Message}";

        if (ex is ArgumentException arg)
            return arg.Message;

        return "Something went wrong. If you were decrypting, check your key and that the file is a valid .enc from Cipher Nest.";
    }
}
