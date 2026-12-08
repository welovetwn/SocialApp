using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SocialApp.Application.Posts;
using SocialApp.Application.Social;
using SocialApp.Application.Validation;
using SocialApp.Domain.Entities;
using SocialApp.Domain.Enums;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.Controllers;

[ApiController]
[Route("api")]
public class SocialController(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet("posts/{postId:guid}/like-state")]
    [AllowAnonymous]
    public async Task<ActionResult<object>> LikeState(Guid postId)
    {
        var userId = userManager.GetUserId(User);
        var liked = userId is not null && await dbContext.PostLikes.AnyAsync(like => like.PostId == postId && like.UserId == userId);
        return Ok(new { postId, liked, likeCount = await CountLikesAsync(postId) });
    }

    [HttpPost("posts/{postId:guid}/like")]
    [EnableRateLimiting("content")]
    [Authorize]
    public async Task<ActionResult<object>> Like(Guid postId)
    {
        var postExists = await dbContext.Posts.AnyAsync(post => post.Id == postId && post.Status == PostStatus.Published);
        if (!postExists) return NotFound();

        var userId = userManager.GetUserId(User)!;
        var exists = await dbContext.PostLikes.AnyAsync(like => like.PostId == postId && like.UserId == userId);
        if (!exists)
        {
            dbContext.PostLikes.Add(new PostLike { PostId = postId, UserId = userId, CreatedAt = DateTimeOffset.UtcNow });
            await dbContext.SaveChangesAsync();
        }

        return Ok(new { postId, liked = true, likeCount = await CountLikesAsync(postId) });
    }

    [HttpDelete("posts/{postId:guid}/like")]
    [EnableRateLimiting("content")]
    [Authorize]
    public async Task<ActionResult<object>> Unlike(Guid postId)
    {
        var userId = userManager.GetUserId(User)!;
        var like = await dbContext.PostLikes.SingleOrDefaultAsync(item => item.PostId == postId && item.UserId == userId);
        if (like is not null)
        {
            dbContext.PostLikes.Remove(like);
            await dbContext.SaveChangesAsync();
        }

        return Ok(new { postId, liked = false, likeCount = await CountLikesAsync(postId) });
    }

    [HttpPost("users/{handle}/follow")]
    [EnableRateLimiting("content")]
    [Authorize]
    public async Task<ActionResult<FollowStateResponse>> Follow(string handle)
    {
        var target = await LoadProfileAsync(handle);
        if (target is null) return NotFound();

        var userId = userManager.GetUserId(User)!;
        if (target.UserId == userId) return BadRequest(new { error = "不能追蹤自己。" });

        var exists = await dbContext.Follows.AnyAsync(follow => follow.FollowerId == userId && follow.FolloweeId == target.UserId);
        if (!exists)
        {
            dbContext.Follows.Add(new Follow { FollowerId = userId, FolloweeId = target.UserId, CreatedAt = DateTimeOffset.UtcNow });
            await dbContext.SaveChangesAsync();
        }

        return Ok(await ToFollowStateAsync(target));
    }

    [HttpDelete("users/{handle}/follow")]
    [EnableRateLimiting("content")]
    [Authorize]
    public async Task<ActionResult<FollowStateResponse>> Unfollow(string handle)
    {
        var target = await LoadProfileAsync(handle);
        if (target is null) return NotFound();

        var userId = userManager.GetUserId(User)!;
        var follow = await dbContext.Follows.SingleOrDefaultAsync(item => item.FollowerId == userId && item.FolloweeId == target.UserId);
        if (follow is not null)
        {
            dbContext.Follows.Remove(follow);
            await dbContext.SaveChangesAsync();
        }

        return Ok(await ToFollowStateAsync(target));
    }

    [HttpGet("users/{handle}/follow-state")]
    public async Task<ActionResult<FollowStateResponse>> FollowState(string handle)
    {
        var target = await LoadProfileAsync(handle);
        if (target is null) return NotFound();
        return Ok(await ToFollowStateAsync(target));
    }

    [HttpGet("feed/latest")]
    [AllowAnonymous]
    public Task<ActionResult<FeedResponse>> LatestFeed([FromQuery] string? cursor, [FromQuery] int take = 20)
    {
        return GetFeed(cursor, take, null);
    }

    [HttpGet("feed/following")]
    [Authorize]
    public Task<ActionResult<FeedResponse>> FollowingFeed([FromQuery] string? cursor, [FromQuery] int take = 20)
    {
        return GetFeed(cursor, take, userManager.GetUserId(User));
    }

    private async Task<ActionResult<FeedResponse>> GetFeed(string? cursor, int take, string? followingUserId)
    {
        take = Math.Clamp(take, 1, 50);
        var query = dbContext.Posts
            .AsNoTracking()
            .Where(post => post.Status == PostStatus.Published && post.PublishedAt != null);

        if (followingUserId is not null)
        {
            query = query.Where(post => dbContext.Follows.Any(follow =>
                follow.FollowerId == followingUserId && follow.FolloweeId == post.AuthorId));
        }

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            if (!FeedCursor.TryDecode(cursor, out var cursorTime, out var cursorPostId))
            {
                return BadRequest(new { error = "分頁 cursor 格式不正確。" });
            }

            var cursorPostIdText = cursorPostId.ToString();
            query = query.Where(post =>
                post.PublishedAt < cursorTime ||
                (post.PublishedAt == cursorTime && post.Id.ToString().ToLower().CompareTo(cursorPostIdText) < 0));
        }

        var posts = await query
            .OrderByDescending(post => post.PublishedAt)
            .ThenByDescending(post => post.Id.ToString().ToLower())
            .Take(take + 1)
            .Include(post => post.PostTags)
                .ThenInclude(postTag => postTag.Tag)
            .ToListAsync();

        var hasMore = posts.Count > take;
        var page = posts.Take(take).ToList();
        var nextCursor = hasMore && page.LastOrDefault()?.PublishedAt is { } publishedAt
            ? FeedCursor.Encode(publishedAt, page[^1].Id)
            : null;

        return Ok(new FeedResponse(await ToListResponsesAsync(page), nextCursor));
    }

    private async Task<int> CountLikesAsync(Guid postId)
    {
        return await dbContext.PostLikes.CountAsync(like => like.PostId == postId);
    }

    private async Task<Profile?> LoadProfileAsync(string handle)
    {
        var normalizedHandle = HandleValidator.Normalize(handle);
        return await dbContext.Profiles.SingleOrDefaultAsync(profile => profile.Handle == normalizedHandle);
    }

    private async Task<FollowStateResponse> ToFollowStateAsync(Profile target)
    {
        var currentUserId = userManager.GetUserId(User);
        var isFollowing = currentUserId is not null && await dbContext.Follows.AnyAsync(follow =>
            follow.FollowerId == currentUserId && follow.FolloweeId == target.UserId);
        var followerCount = await dbContext.Follows.CountAsync(follow => follow.FolloweeId == target.UserId);
        var followingCount = await dbContext.Follows.CountAsync(follow => follow.FollowerId == target.UserId);
        return new FollowStateResponse(target.Handle, isFollowing, followerCount, followingCount);
    }

    private async Task<IReadOnlyList<PostListItemResponse>> ToListResponsesAsync(IReadOnlyList<Post> posts)
    {
        var profiles = await dbContext.Profiles
            .AsNoTracking()
            .Where(profile => posts.Select(post => post.AuthorId).Distinct().Contains(profile.UserId))
            .ToDictionaryAsync(profile => profile.UserId);
        var postIds = posts.Select(post => post.Id).ToList();
        var likes = await dbContext.PostLikes.Where(like => postIds.Contains(like.PostId)).GroupBy(like => like.PostId).Select(group => new { group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.Key, item => item.Count);
        var comments = await dbContext.Comments.Where(comment => postIds.Contains(comment.PostId) && comment.Status == CommentStatus.Visible).GroupBy(comment => comment.PostId).Select(group => new { group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.Key, item => item.Count);

        return posts.Select(post =>
        {
            var profile = profiles.GetValueOrDefault(post.AuthorId);
            return new PostListItemResponse(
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
                new PostAuthorResponse(post.AuthorId, profile?.Handle ?? "unknown", profile?.DisplayName ?? "Unknown user", profile?.AvatarUrl),
                post.PostTags.Select(postTag => postTag.Tag).Where(tag => tag is not null).Select(tag => new PostTagResponse(tag!.Name, tag.Slug)).ToList(),
                likes.GetValueOrDefault(post.Id),
                comments.GetValueOrDefault(post.Id));
        }).ToList();
    }
}
