using SocialApp.Application.Social;

namespace SocialApp.Application.UnitTests;

public class FeedCursorTests
{
    [Fact]
    public void EncodeDecode_RoundTripsPublishedAtAndPostId()
    {
        var publishedAt = new DateTimeOffset(2026, 12, 8, 7, 30, 15, TimeSpan.Zero).AddTicks(1234);
        var postId = Guid.NewGuid();

        var cursor = FeedCursor.Encode(publishedAt, postId);

        Assert.DoesNotContain('+', cursor);
        Assert.DoesNotContain('/', cursor);
        Assert.DoesNotContain('=', cursor);
        Assert.True(FeedCursor.TryDecode(cursor, out var decodedPublishedAt, out var decodedPostId));
        Assert.Equal(publishedAt, decodedPublishedAt);
        Assert.Equal(postId, decodedPostId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-cursor")]
    [InlineData("aaaa")]
    public void TryDecode_InvalidCursor_ReturnsFalse(string? cursor)
    {
        Assert.False(FeedCursor.TryDecode(cursor, out _, out _));
    }
}
