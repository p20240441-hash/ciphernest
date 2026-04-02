using System.Text;
using FileEncryptor.Wpf.Services;
using Xunit;

namespace FileEncryptor.Wpf.Tests;

/// <summary>
/// PBKDF2 iterations dominate runtime; we still verify every format with small payloads.
/// </summary>
public class CryptoServiceTests
{
    [Theory]
    [InlineData(CryptoService.FormatEncapp1)]
    [InlineData(CryptoService.FormatChacha20)]
    [InlineData(CryptoService.FormatAesCbcHmac)]
    public void RoundTrip_SmallPayload_600kFamily(string formatTag)
    {
        var plain = Encoding.UTF8.GetBytes("cipher-nest");
        const string key = "test-password-12345678";
        var blob = CryptoService.EncryptBytes(plain, key, ".txt", formatTag);
        var (dec, suffix) = CryptoService.DecryptBytes(blob, key);
        Assert.Equal(plain, dec);
        Assert.Equal(".txt", suffix);
    }

    [Fact]
    public void RoundTrip_Pbkdf2_1m_AesGcm()
    {
        var plain = new byte[] { 1, 2, 3 };
        const string key = "test-password-12345678";
        var blob = CryptoService.EncryptBytes(plain, key, ".bin", CryptoService.FormatEncappPbkdf2_1m);
        var (dec, _) = CryptoService.DecryptBytes(blob, key);
        Assert.Equal(plain, dec);
    }

    [Fact]
    public void RoundTrip_Pbkdf2_1m_ChaCha()
    {
        var plain = new byte[] { 9 };
        const string key = "test-password-12345678";
        var blob = CryptoService.EncryptBytes(plain, key, "", CryptoService.FormatChachaPbkdf2_1m);
        var (dec, suffix) = CryptoService.DecryptBytes(blob, key);
        Assert.Equal(plain, dec);
        Assert.Equal("", suffix);
    }

    [Fact]
    public void Encapp1_VersionByte_Is1_ForPythonInterop()
    {
        var plain = Encoding.UTF8.GetBytes("hello");
        var blob = CryptoService.EncryptBytes(plain, "pw", ".txt", CryptoService.FormatEncapp1);
        Assert.Equal(1, blob[8]);
    }

    [Fact]
    public void ReadOriginalSuffixFromHeader_MatchesSuffix()
    {
        var plain = Encoding.UTF8.GetBytes("x");
        var blob = CryptoService.EncryptBytes(plain, "k", ".pdf", CryptoService.FormatChacha20);
        var suffix = CryptoService.ReadOriginalSuffixFromHeader(blob);
        Assert.Equal(".pdf", suffix);
    }

    [Fact]
    public void WrongKey_Fails()
    {
        var plain = Encoding.UTF8.GetBytes("secret");
        var blob = CryptoService.EncryptBytes(plain, "good-key-12345678", ".enc", CryptoService.FormatEncapp1);
        Assert.Throws<CryptoException>(() => CryptoService.DecryptBytes(blob, "wrong-key-12345678"));
    }
}
