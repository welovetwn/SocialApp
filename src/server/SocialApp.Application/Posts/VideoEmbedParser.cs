using System.Text.RegularExpressions;

namespace SocialApp.Application.Posts;

public record VideoEmbedInfo(string Provider, string EmbedUrl, string EmbedId);

public static partial class VideoEmbedParser
{
    public static bool TryParse(string? input, out VideoEmbedInfo? embedInfo)
    {
        embedInfo = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        if (host is "youtu.be")
        {
            var id = uri.AbsolutePath.Trim('/');
            return TryCreateYouTubeEmbed(id, out embedInfo);
        }

        if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com")
        {
            if (uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase))
            {
                var query = ParseQuery(uri.Query);
                return query.TryGetValue("v", out var id) && TryCreateYouTubeEmbed(id, out embedInfo);
            }

            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 2 && segments[0] is "embed" or "shorts" or "live")
            {
                return TryCreateYouTubeEmbed(segments[1], out embedInfo);
            }
        }

        if (host is "vimeo.com" or "www.vimeo.com")
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 1 && VimeoIdRegex().IsMatch(segments[0]))
            {
                var id = segments[0];
                embedInfo = new VideoEmbedInfo("Vimeo", $"https://player.vimeo.com/video/{id}", id);
                return true;
            }
        }

        if (host is "player.vimeo.com")
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 2 && segments[0] == "video" && VimeoIdRegex().IsMatch(segments[1]))
            {
                var id = segments[1];
                embedInfo = new VideoEmbedInfo("Vimeo", $"https://player.vimeo.com/video/{id}", id);
                return true;
            }
        }

        return false;
    }

    private static bool TryCreateYouTubeEmbed(string? id, out VideoEmbedInfo? embedInfo)
    {
        embedInfo = null;
        if (string.IsNullOrWhiteSpace(id) || !YouTubeIdRegex().IsMatch(id))
        {
            return false;
        }

        embedInfo = new VideoEmbedInfo("YouTube", $"https://www.youtube.com/embed/{id}", id);
        return true;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]);
            var value = parts.Length == 2 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
            result[key] = value;
        }

        return result;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{6,20}$")]
    private static partial Regex YouTubeIdRegex();

    [GeneratedRegex("^[0-9]{5,20}$")]
    private static partial Regex VimeoIdRegex();
}
