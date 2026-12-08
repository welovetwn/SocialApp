using System.ComponentModel.DataAnnotations;
using SocialApp.Application.Posts;

namespace SocialApp.Application.Social;

public class CreateCommentRequest
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Body { get; set; } = string.Empty;

    public Guid? ParentCommentId { get; set; }
}

public record CommentAuthorResponse(
    string UserId,
    string Handle,
    string DisplayName,
    string? AvatarUrl);

public record CommentResponse(
    Guid Id,
    Guid PostId,
    Guid? ParentCommentId,
    string Body,
    DateTimeOffset CreatedAt,
    CommentAuthorResponse Author,
    IReadOnlyList<CommentResponse> Replies);

public record FollowStateResponse(
    string Handle,
    bool IsFollowing,
    int FollowerCount,
    int FollowingCount);

public record FeedResponse(IReadOnlyList<PostListItemResponse> Items, string? NextCursor);
