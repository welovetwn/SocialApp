using SocialApp.Domain.Enums;

namespace SocialApp.Domain.Entities;

public class Comment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public string AuthorId { get; set; } = string.Empty;
    public Guid? ParentCommentId { get; set; }
    public string Body { get; set; } = string.Empty;
    public CommentStatus Status { get; set; } = CommentStatus.Visible;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Post? Post { get; set; }
    public Comment? ParentComment { get; set; }
    public List<Comment> Replies { get; set; } = [];
}
