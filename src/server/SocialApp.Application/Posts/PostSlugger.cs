using System.Globalization;
using System.Text;

namespace SocialApp.Application.Posts;

public static class PostSlugger
{
    public static string CreateBaseSlug(string? title, string fallback = "post")
    {
        var source = string.IsNullOrWhiteSpace(title) ? fallback : title.Trim();
        var normalized = source.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        var previousWasDash = false;

        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
                previousWasDash = false;
                continue;
            }

            if (!previousWasDash && builder.Length > 0)
            {
                builder.Append('-');
                previousWasDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        if (slug.Length > 100)
        {
            slug = slug[..100].Trim('-');
        }

        return string.IsNullOrWhiteSpace(slug) ? fallback : slug;
    }
}
