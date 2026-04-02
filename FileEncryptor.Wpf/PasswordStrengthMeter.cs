using System.Windows.Media;

namespace FileEncryptor.Wpf;

internal static class PasswordStrengthMeter
{
    public const int MaxLevel = 4;

    /// <summary>Returns 0 when empty, otherwise 1–4.</summary>
    public static int GetLevel(string password)
    {
        if (string.IsNullOrEmpty(password))
            return 0;

        var score = 0;
        if (password.Length >= 8)
            score += 2;
        else if (password.Length >= 6)
            score += 1;

        if (password.Length >= 12)
            score += 1;

        var kinds = 0;
        if (password.Any(char.IsLower))
            kinds++;
        if (password.Any(char.IsUpper))
            kinds++;
        if (password.Any(char.IsDigit))
            kinds++;
        if (password.Any(c => !char.IsLetterOrDigit(c)))
            kinds++;
        score += Math.Min(kinds, 2);

        return score switch
        {
            <= 1 => 1,
            <= 3 => 2,
            <= 5 => 3,
            _ => 4
        };
    }

    public static (string Label, Color Bar) GetLabelAndBarColor(int level)
    {
        return level switch
        {
            0 => ("", Color.FromRgb(0x3F, 0x3F, 0x46)),
            1 => ("Weak — add length and character types", Color.FromRgb(0xEF, 0x44, 0x44)),
            2 => ("Fair", Color.FromRgb(0xF5, 0x9E, 0x0B)),
            3 => ("Good", Color.FromRgb(0x84, 0xCC, 0x16)),
            _ => ("Strong", Color.FromRgb(0x22, 0xC5, 0x5E)),
        };
    }
}
