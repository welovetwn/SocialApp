using SocialApp.Application.Posts;

namespace SocialApp.Application.UnitTests;

public class PostSluggerTests
{
    [Theory]
    [InlineData("Hello World", "hello-world")]
    [InlineData("  Multiple   Spaces  ", "multiple-spaces")]
    [InlineData("Café au lait", "cafe-au-lait")]
    [InlineData("繁體中文 標題", "繁體中文-標題")]
    [InlineData("!!!", "post")]
    public void CreateBaseSlug_NormalizesTitles(string title, string expected)
    {
        Assert.Equal(expected, PostSlugger.CreateBaseSlug(title));
    }
}
