using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FileEncryptor.Wpf.Services;

namespace FileEncryptor.Wpf;

/// <summary>
/// Pushes activity rows to the Cipher Nest website API so the online dashboard matches the app.
/// Requires a successful sign-in (JWT stored in memory until sign-out).
/// </summary>
internal static class CloudActivitySync
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(20),
    };

    private static string? _jwt;

    public static void ClearSession() => _jwt = null;

    /// <summary>Call after successful local login, before clearing the password box.</summary>
    public static async Task TryStoreTokenAsync(string email, string password, CancellationToken ct = default)
    {
        _jwt = null;
        var baseUrl = WebsiteLinks.BaseUrl.TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl))
            return;

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/v1/auth/token")
            {
                Content = JsonContent.Create(
                    new TokenRequestBody(email, password),
                    options: new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
            };
            using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                return;

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            if (doc.RootElement.TryGetProperty("accessToken", out var at))
                _jwt = at.GetString();
        }
        catch (HttpRequestException)
        {
            // offline or bad URL
        }
        catch (TaskCanceledException)
        {
        }
    }

    public static async Task TryPostActivityAsync(ActivityEntry entry, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_jwt))
            return;

        var baseUrl = WebsiteLinks.BaseUrl.TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl))
            return;

        try
        {
            var body = new
            {
                utc = entry.Utc.Kind == DateTimeKind.Utc ? entry.Utc : entry.Utc.ToUniversalTime(),
                kind = entry.Kind,
                success = entry.Success,
                inputFile = entry.InputFile,
                outputFile = entry.OutputFile,
                errorHint = entry.ErrorHint,
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/v1/Activity")
            {
                Content = JsonContent.Create(body, options: new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                }),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _jwt);

            using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                _jwt = null;
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }
    }

    private sealed record TokenRequestBody(string Email, string Password);
}
