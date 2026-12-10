using System;
using System.Collections.Generic;
using System.Text;

// Cleans up the name a player types before it is shown to everyone. No Unity
// or Fish-Net dependency, so the test project compiles it directly.
public static class PlayerNameRules
{
    public const int MaxLength = 16;
    public const string Fallback = "Soldier";

    // Trimmed, single-spaced, at most MaxLength characters, with control
    // characters and '<' '>' removed (TextMeshPro would read those as rich
    // text tags). Empty when nothing usable is left.
    public static string Sanitize(string raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return "";
        }

        StringBuilder builder = new StringBuilder(raw.Length);
        bool pendingSpace = false;

        foreach (char c in raw)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (char.IsControl(c) || c == '<' || c == '>')
            {
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        string clean = builder.ToString();

        return clean.Length > MaxLength ? clean.Substring(0, MaxLength).TrimEnd() : clean;
    }

    // Sanitized name, or Fallback when the player left it blank.
    public static string SanitizeOrFallback(string raw)
    {
        string clean = Sanitize(raw);
        return clean.Length > 0 ? clean : Fallback;
    }

    // Two players called "Alex" become "Alex" and "Alex (2)". Comparison
    // ignores case so "alex" does not sneak past either.
    public static string MakeUnique(string name, IEnumerable<string> taken)
    {
        HashSet<string> used = new HashSet<string>(taken ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

        if (!used.Contains(name))
        {
            return name;
        }

        for (int n = 2; ; n++)
        {
            string suffix = " (" + n + ")";
            string stem = name.Length + suffix.Length > MaxLength
                ? name.Substring(0, Math.Max(1, MaxLength - suffix.Length)).TrimEnd()
                : name;
            string candidate = stem + suffix;

            if (!used.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
