namespace CipherNest.Web.Models;

public sealed class ActivityLogEntry
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public DateTime Utc { get; set; }
    public string Kind { get; set; } = "";
    public bool Success { get; set; }
    public string? InputFile { get; set; }
    public string? OutputFile { get; set; }
    public string? ErrorHint { get; set; }
}
