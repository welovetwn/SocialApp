using System.Text.RegularExpressions;

namespace SocialApp.Application.Validation;

public static partial class HandleValidator
{
    public static bool IsValid(string? handle)
    {
        return !string.IsNullOrWhiteSpace(handle) && HandleRegex().IsMatch(handle);
    }

    public static string Normalize(string handle)
    {
        return handle.Trim().ToLowerInvariant();
    }

    [GeneratedRegex("^[a-z0-9_]{3,32}$")]
    private static partial Regex HandleRegex();
}
