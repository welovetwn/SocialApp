using SocialApp.Domain.Enums;

namespace SocialApp.Domain.Entities;

public class Post
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AuthorId { get; set; } = string.Empty;
    public PostKind Kind { get; set; }
    public string? Title { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string BodyMarkdown { get; set; } = string.Empty;
    public string? EmbedProvider { get; set; }
    public string? EmbedUrl { get; set; }
    public string? EmbedId { get; set; }
    public string? CoverImageUrl { get; set; }
    public PostStatus Status { get; set; } = PostStatus.Draft;
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<PostTag> PostTags { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
    public List<PostLike> Likes { get; set; } = [];
}
