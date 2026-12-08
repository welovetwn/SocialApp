using System.Globalization;
using System.Text;

namespace SocialApp.Application.Social;

public static class FeedCursor
{
    public static string Encode(DateTimeOffset publishedAt, Guid postId)
    {
        var raw = string.Create(CultureInfo.InvariantCulture, $"{publishedAt.UtcDateTime.Ticks}:{postId:N}");
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryDecode(string? cursor, out DateTimeOffset publishedAt, out Guid postId)
    {
        publishedAt = default;
        postId = default;
        if (string.IsNullOrWhiteSpace(cursor)) return false;

        try
        {
            var base64 = cursor.Replace('-', '+').Replace('_', '/');
            var padding = (4 - base64.Length % 4) % 4;
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(base64 + new string('=', padding)));
            var parts = raw.Split(':');
            if (parts.Length != 2) return false;
            if (!long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)) return false;
            if (!Guid.TryParseExact(parts[1], "N", out postId)) return false;

            publishedAt = new DateTimeOffset(ticks, TimeSpan.Zero);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
