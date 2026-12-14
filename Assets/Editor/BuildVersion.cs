using System;

// Version-string helpers for the playtest build menu. No Unity dependency,
// so the test project compiles it directly.
public static class BuildVersion
{
    // "0.2.0" -> "0.2.1", "0.2" -> "0.2.1", "1" -> "1.0.1".
    // Anything after a '-' or '+' (e.g. "0.2.0-test") is dropped.
    // Unreadable input starts over at "0.0.1".
    public static string BumpPatch(string version)
    {
        string core = (version ?? "").Trim();
        int suffix = core.IndexOfAny(new[] { '-', '+' });

        if (suffix >= 0)
        {
            core = core.Substring(0, suffix);
        }

        string[] parts = core.Split('.');
        int[] numbers = new int[3];

        for (int i = 0; i < 3; i++)
        {
            if (i >= parts.Length)
            {
                continue;
            }

            if (!int.TryParse(parts[i], out numbers[i]) || numbers[i] < 0)
            {
                return "0.0.1";
            }
        }

        numbers[2]++;

        return numbers[0] + "." + numbers[1] + "." + numbers[2];
    }

    // Folder and zip name for a build: letters, digits, '.', '-' and '_'
    // only, so it is safe in a path and in a download link.
    public static string BuildFolderName(string productName, string version)
    {
        return SafeName(productName) + "-v" + SafeName(version);
    }

    private static string SafeName(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "Unnamed";
        }

        char[] chars = text.Trim().ToCharArray();

        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            bool keep = char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_';
            chars[i] = keep ? c : '_';
        }

        string result = new string(chars);

        while (result.Contains("__"))
        {
            result = result.Replace("__", "_");
        }

        return result.Trim('_').Length > 0 ? result.Trim('_') : "Unnamed";
    }
}
