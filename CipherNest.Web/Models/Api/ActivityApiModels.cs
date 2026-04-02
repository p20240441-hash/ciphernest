using System.ComponentModel.DataAnnotations;

namespace CipherNest.Web.Models.Api;

public sealed class TokenRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

public sealed class TokenResponse
{
    public string AccessToken { get; set; } = "";
    public string TokenType { get; set; } = "Bearer";
    public int ExpiresIn { get; set; }
}

public sealed class ActivityCreateRequest
{
    public DateTime? Utc { get; set; }

    [Required]
    [MaxLength(32)]
    public string Kind { get; set; } = "";

    public bool Success { get; set; }

    [MaxLength(512)]
    public string? InputFile { get; set; }

    [MaxLength(512)]
    public string? OutputFile { get; set; }

    [MaxLength(512)]
    public string? ErrorHint { get; set; }
}
