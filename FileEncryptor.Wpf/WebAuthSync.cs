using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FileEncryptor.Wpf.Services;

namespace FileEncryptor.Wpf;

/// <summary>
/// If local login fails, verify credentials against the Cipher Nest website API and
/// create or update the local SQLite profile so the same email/password works offline.
/// </summary>
internal static class WebAuthSync
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15),
    };

    /// <returns>True if the website accepted the password and local store was updated or created.</returns>
    public static async Task<bool> TryEnsureLocalAccountAsync(LocalAuthService auth, string email, string password, CancellationToken ct = default)
    {
        var baseUrl = WebsiteLinks.BaseUrl.TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl))
            return false;

        try
        {
            var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/v1/auth/token")
            {
                Content = JsonContent.Create(new TokenRequestDto { Email = email, Password = password }),
            };
            using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.StatusCode != System.Net.HttpStatusCode.OK)
                return false;

            var emailN = LocalAuthService.NormalizeEmail(email);
            if (auth.EmailExists(emailN))
                auth.UpdatePassword(emailN, password);
            else
                auth.Register(emailN, password, null, null);

            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    private sealed class TokenRequestDto
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = "";

        [JsonPropertyName("password")]
        public string Password { get; set; } = "";
    }
}
