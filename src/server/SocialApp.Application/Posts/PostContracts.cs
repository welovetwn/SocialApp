using System.ComponentModel.DataAnnotations;
using SocialApp.Domain.Enums;

namespace SocialApp.Application.Posts;

public class UpsertPostRequest
{
    [Required]
    public PostKind Kind { get; set; }

    [StringLength(160, MinimumLength = 1)]
    public string? Title { get; set; }

    [MaxLength(500)]
    public string? Summary { get; set; }

    [Required]
    [StringLength(50000, MinimumLength = 1)]
    public string BodyMarkdown { get; set; } = string.Empty;

    [MaxLength(1000)]
    [Url]
    public string? EmbedUrl { get; set; }

    [MaxLength(1000)]
    [Url]
    public string? CoverImageUrl { get; set; }

    [MaxLength(10)]
    public List<string> Tags { get; set; } = [];

    public PostStatus Status { get; set; } = PostStatus.Draft;
}

public record PostAuthorResponse(
    string UserId,
    string Handle,
    string DisplayName,
    string? AvatarUrl);

public record PostTagResponse(
    string Name,
    string Slug);

public record TagSummaryResponse(
    string Name,
    string Slug,
    int PostCount);

public record PostListItemResponse(
    Guid Id,
    PostKind Kind,
    string? Title,
    string Slug,
    string? Summary,
    string? CoverImageUrl,
    string? EmbedProvider,
    string? EmbedUrl,
    PostStatus Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    PostAuthorResponse Author,
    IReadOnlyList<PostTagResponse> Tags,
    int LikeCount,
    int CommentCount);

public record PostDetailResponse(
    Guid Id,
    PostKind Kind,
    string? Title,
    string Slug,
    string? Summary,
    string BodyMarkdown,
    string? CoverImageUrl,
    string? EmbedProvider,
    string? EmbedUrl,
    string? EmbedId,
    PostStatus Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    PostAuthorResponse Author,
    IReadOnlyList<PostTagResponse> Tags,
    int LikeCount,
    int CommentCount);
