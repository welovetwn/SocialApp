using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SocialApp.Application.Social;
using SocialApp.Domain.Entities;
using SocialApp.Domain.Enums;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.Controllers;

[ApiController]
[Route("api/posts/{postId:guid}/comments")]
public class CommentsController(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CommentResponse>>> GetComments(Guid postId)
    {
        var postExists = await dbContext.Posts.AnyAsync(post => post.Id == postId && post.Status == PostStatus.Published);
        if (!postExists) return NotFound();

        var comments = await dbContext.Comments
            .AsNoTracking()
            .Where(comment => comment.PostId == postId && comment.Status == CommentStatus.Visible)
            .OrderBy(comment => comment.CreatedAt)
            .ToListAsync();

        var profiles = await dbContext.Profiles
            .AsNoTracking()
            .Where(profile => comments.Select(comment => comment.AuthorId).Distinct().Contains(profile.UserId))
            .ToDictionaryAsync(profile => profile.UserId);

        var responses = comments.Select(comment => ToResponse(comment, profiles, [])).ToList();
        var byParent = responses.Where(comment => comment.ParentCommentId.HasValue)
            .GroupBy(comment => comment.ParentCommentId!.Value)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<CommentResponse>)group.ToList());

        var roots = responses
            .Where(comment => !comment.ParentCommentId.HasValue)
            .Select(comment => comment with { Replies = byParent.GetValueOrDefault(comment.Id, []) })
            .ToList();

        return Ok(roots);
    }

    [HttpPost]
    [Authorize]
    [EnableRateLimiting("content")]
    public async Task<ActionResult<CommentResponse>> Create(Guid postId, CreateCommentRequest request)
    {
        var post = await dbContext.Posts.SingleOrDefaultAsync(item => item.Id == postId && item.Status == PostStatus.Published);
        if (post is null) return NotFound();

        if (request.ParentCommentId.HasValue)
        {
            var parent = await dbContext.Comments.SingleOrDefaultAsync(comment =>
                comment.Id == request.ParentCommentId.Value && comment.PostId == postId && comment.Status == CommentStatus.Visible);
            if (parent is null) return BadRequest(new { error = "找不到要回覆的留言。" });
            if (parent.ParentCommentId.HasValue) return BadRequest(new { error = "目前只支援一層回覆。" });
        }

        var userId = userManager.GetUserId(User)!;
        var comment = new Comment
        {
            PostId = postId,
            AuthorId = userId,
            ParentCommentId = request.ParentCommentId,
            Body = request.Body.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Comments.Add(comment);
        await dbContext.SaveChangesAsync();

        var profile = await dbContext.Profiles.AsNoTracking().SingleOrDefaultAsync(item => item.UserId == userId);
        var response = new CommentResponse(
            comment.Id,
            comment.PostId,
            comment.ParentCommentId,
            comment.Body,
            comment.CreatedAt,
            new CommentAuthorResponse(userId, profile?.Handle ?? "unknown", profile?.DisplayName ?? "Unknown user", profile?.AvatarUrl),
            []);
        return CreatedAtAction(nameof(GetComments), new { postId }, response);
    }

    private static CommentResponse ToResponse(Comment comment, Dictionary<string, Profile> profiles, IReadOnlyList<CommentResponse> replies)
    {
        var profile = profiles.GetValueOrDefault(comment.AuthorId);
        return new CommentResponse(
            comment.Id,
            comment.PostId,
            comment.ParentCommentId,
            comment.Body,
            comment.CreatedAt,
            new CommentAuthorResponse(comment.AuthorId, profile?.Handle ?? "unknown", profile?.DisplayName ?? "Unknown user", profile?.AvatarUrl),
            replies);
    }
}
