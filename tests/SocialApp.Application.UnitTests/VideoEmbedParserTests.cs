using SocialApp.Application.Posts;

namespace SocialApp.Application.UnitTests;

public class VideoEmbedParserTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    public void TryParse_AcceptsSupportedYouTubeUrls(string url, string expectedId)
    {
        var result = VideoEmbedParser.TryParse(url, out var embedInfo);

        Assert.True(result);
        Assert.NotNull(embedInfo);
        Assert.Equal("YouTube", embedInfo.Provider);
        Assert.Equal(expectedId, embedInfo.EmbedId);
        Assert.Equal($"https://www.youtube.com/embed/{expectedId}", embedInfo.EmbedUrl);
    }

    [Theory]
    [InlineData("https://vimeo.com/123456789", "123456789")]
    [InlineData("https://player.vimeo.com/video/123456789", "123456789")]
    public void TryParse_AcceptsSupportedVimeoUrls(string url, string expectedId)
    {
        var result = VideoEmbedParser.TryParse(url, out var embedInfo);

        Assert.True(result);
        Assert.NotNull(embedInfo);
        Assert.Equal("Vimeo", embedInfo.Provider);
        Assert.Equal(expectedId, embedInfo.EmbedId);
        Assert.Equal($"https://player.vimeo.com/video/{expectedId}", embedInfo.EmbedUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-url")]
    [InlineData("https://example.com/video/123")]
    [InlineData("https://www.youtube.com/watch?v=bad")]
    [InlineData("javascript:alert(1)")]
    public void TryParse_RejectsUnsupportedOrInvalidUrls(string? url)
    {
        Assert.False(VideoEmbedParser.TryParse(url, out _));
    }
}
