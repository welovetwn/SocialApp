using SocialApp.Application.Validation;

namespace SocialApp.Application.UnitTests;

public class HandleValidatorTests
{
    [Theory]
    [InlineData("user_01")]
    [InlineData("abc")]
    [InlineData("abcdefghijklmnopqrstuvwxyz123456")]
    public void IsValid_AcceptsValidHandles(string handle)
    {
        Assert.True(HandleValidator.IsValid(handle));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("UPPER")]
    [InlineData("has-dash")]
    [InlineData("有空格")]
    public void IsValid_RejectsInvalidHandles(string? handle)
    {
        Assert.False(HandleValidator.IsValid(handle));
    }

    [Fact]
    public void Normalize_TrimsAndLowercases()
    {
        Assert.Equal("test_user", HandleValidator.Normalize("  Test_User  "));
    }
}
