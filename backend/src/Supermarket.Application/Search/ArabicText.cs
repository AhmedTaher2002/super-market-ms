using System.Text;

namespace Supermarket.Application.Search;

/// <summary>One normalization, used by the API and by the terminal index, so a name typed without a hamza matches on both.</summary>
public static class ArabicText
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var sb = new StringBuilder(value.Length);
        foreach (var raw in value.Trim().ToLowerInvariant())
        {
            var c = raw switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ى' => 'ي',
                'ؤ' => 'و',
                'ئ' => 'ي',
                'ة' => 'ه',
                'ـ' => '\0',
                _ => raw
            };
            if (c == '\0') continue;
            if (c >= '\u064B' && c <= '\u0652') continue;
            if (c == ' ') { if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' '); continue; }
            sb.Append(c);
        }
        return sb.ToString().Trim();
    }
}
