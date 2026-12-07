namespace SocialApp.Domain.Entities;

public class PostLike
{
    public Guid PostId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Post? Post { get; set; }
}
