using System.Diagnostics;

namespace FileEncryptor.Wpf;

/// <summary>
/// Base URL for the Cipher Nest website. Override with environment variable CIPHER_NEST_WEB_URL (no trailing slash).
/// Default matches HTTPS port in CipherNest.Web Properties/launchSettings.json (profile https).
/// </summary>
public static class WebsiteLinks
{
    public static string BaseUrl
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("CIPHER_NEST_WEB_URL")?.Trim().TrimEnd('/');
            if (!string.IsNullOrEmpty(env))
                return env;
            // HTTP avoids dev certificate issues; match CipherNest.Web launch profile "http".
            return "http://localhost:5177";
        }
    }

    public static Uri Login => new($"{BaseUrl}/Account/Login", UriKind.Absolute);
    public static Uri Register => new($"{BaseUrl}/Account/Register", UriKind.Absolute);

    public static void OpenInBrowser(Uri uri)
    {
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }
}
