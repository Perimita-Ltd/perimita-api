using System.Text.RegularExpressions;

namespace Perimita.API.Application.Common;

public static class PhoneNumber
{
    /// <summary>
    /// Normalises Nigerian numbers to E.164 (+234XXXXXXXXXX).
    /// Must produce exactly what Firebase puts in the token, or /auth/verify
    /// will return not_registered for a legitimately registered resident.
    /// </summary>
    public static bool TryNormalise(string? input, out string e164)
    {
        e164 = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;

        // Strip everything that isn't a digit or a leading +
        var s = Regex.Replace(input.Trim(), @"[^\d+]", "");

        if (s.StartsWith("+234")) s = s[4..];
        else if (s.StartsWith("234")) s = s[3..];
        else if (s.StartsWith("0")) s = s[1..];
        else if (s.StartsWith("+")) return false; // some other country — reject for MVP

        // National significant number for NG mobile is 10 digits: 8XXXXXXXXX / 7XXXXXXXXX / 9XXXXXXXXX
        if (s.Length != 10) return false;
        if (s[0] is not ('7' or '8' or '9')) return false;

        e164 = "+234" + s;
        return true;
    }
}