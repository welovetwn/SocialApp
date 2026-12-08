using System.Linq.Expressions;
using SocialApp.Domain.Entities;
using SocialApp.Domain.Enums;

namespace SocialApp.Application.Posts;

public sealed record PostListRow(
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
    string AuthorId,
    IReadOnlyList<PostTagResponse> Tags,
    int LikeCount,
    int CommentCount);

public static class PostListProjection
{
    public static Expression<Func<Post, PostListRow>> Selector => post => new PostListRow(
        post.Id,
        post.Kind,
        post.Title,
        post.Slug,
        post.Summary,
        post.CoverImageUrl,
        post.EmbedProvider,
        post.EmbedUrl,
        post.Status,
        post.PublishedAt,
        post.CreatedAt,
        post.UpdatedAt,
        post.AuthorId,
        post.PostTags
            .Select(postTag => new PostTagResponse(postTag.Tag!.Name, postTag.Tag.Slug))
            .ToList(),
        post.Likes.Count,
        post.Comments.Count(comment => comment.Status == CommentStatus.Visible));
}
