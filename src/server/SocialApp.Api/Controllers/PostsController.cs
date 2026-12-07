using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SocialApp.Application.Posts;
using SocialApp.Application.Validation;
using SocialApp.Domain.Entities;
using SocialApp.Domain.Enums;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.Controllers;

[ApiController]
[Route("api/posts")]
public class PostsController(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<PostListItemResponse>>> GetPublishedPosts(
        [FromQuery] PostKind? kind,
        [FromQuery] string? tag,
        [FromQuery] string? author,
        [FromQuery] int take = 30)
    {
        take = Math.Clamp(take, 1, 50);
        var query = dbContext.Posts
            .AsNoTracking()
            .Where(post => post.Status == PostStatus.Published);

        if (kind.HasValue)
        {
            query = query.Where(post => post.Kind == kind.Value);
        }

        if (!string.IsNullOrWhiteSpace(tag))
        {
            var normalizedTag = PostSlugger.CreateBaseSlug(tag, "tag");
            query = query.Where(post => post.PostTags.Any(postTag => postTag.Tag!.Slug == normalizedTag));
        }

        if (!string.IsNullOrWhiteSpace(author))
        {
            var normalizedHandle = HandleValidator.Normalize(author);
            query = query.Where(post => dbContext.Profiles.Any(profile =>
                profile.UserId == post.AuthorId && profile.Handle == normalizedHandle));
        }

        var posts = await query
            .AsSplitQuery()
            .OrderByDescending(post => post.PublishedAt)
            .ThenByDescending(post => post.CreatedAt)
            .Take(take)
            .Include(post => post.Likes)
            .Include(post => post.Comments)
            .Include(post => post.PostTags)
                .ThenInclude(postTag => postTag.Tag)
            .ToListAsync();

        return Ok(await ToListResponsesAsync(posts));
    }

    [HttpGet("mine")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<PostListItemResponse>>> GetMyPosts()
    {
        var userId = GetRequiredUserId();
        var posts = await dbContext.Posts
            .AsNoTracking()
            .AsSplitQuery()
            .Where(post => post.AuthorId == userId)
            .OrderByDescending(post => post.UpdatedAt)
            .Take(100)
            .Include(post => post.Likes)
            .Include(post => post.Comments)
            .Include(post => post.PostTags)
                .ThenInclude(postTag => postTag.Tag)
            .ToListAsync();

        return Ok(await ToListResponsesAsync(posts));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PostDetailResponse>> GetById(Guid id)
    {
        var post = await LoadPostAsync(id);
        if (post is null)
        {
            return NotFound();
        }

        var currentUserId = userManager.GetUserId(User);
        if (post.Status != PostStatus.Published && post.AuthorId != currentUserId)
        {
            return NotFound();
        }

        return Ok(await ToDetailResponseAsync(post));
    }

    [HttpGet("by-handle/{handle}/{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<PostDetailResponse>> GetByHandleAndSlug(string handle, string slug)
    {
        var normalizedHandle = HandleValidator.Normalize(handle);
        var post = await dbContext.Posts
            .AsNoTracking()
            .Where(item => item.Status == PostStatus.Published && item.Slug == slug)
            .Where(item => dbContext.Profiles.Any(profile =>
                profile.UserId == item.AuthorId && profile.Handle == normalizedHandle))
            .Include(item => item.PostTags)
                .ThenInclude(postTag => postTag.Tag)
            .SingleOrDefaultAsync();

        if (post is null)
        {
            return NotFound();
        }

        return Ok(await ToDetailResponseAsync(post));
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<PostDetailResponse>> Create(UpsertPostRequest request)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var userId = GetRequiredUserId();
        var baseSlug = PostSlugger.CreateBaseSlug(request.Title ?? request.BodyMarkdown[..Math.Min(30, request.BodyMarkdown.Length)]);
        var slug = await CreateUniqueSlugAsync(userId, baseSlug);
        var now = DateTimeOffset.UtcNow;
        var embedInfo = GetEmbedInfo(request);

        var post = new Post
        {
            AuthorId = userId,
            Kind = request.Kind,
            Title = NormalizeNullable(request.Title),
            Slug = slug,
            Summary = NormalizeNullable(request.Summary),
            BodyMarkdown = request.BodyMarkdown.Trim(),
            EmbedProvider = embedInfo?.Provider,
            EmbedUrl = embedInfo?.EmbedUrl,
            EmbedId = embedInfo?.EmbedId,
            CoverImageUrl = NormalizeNullable(request.CoverImageUrl),
            Status = request.Status,
            PublishedAt = request.Status == PostStatus.Published ? now : null,
            CreatedAt = now,
            UpdatedAt = now
        };

        dbContext.Posts.Add(post);
        await ReplaceTagsAsync(post, request.Tags);
        await dbContext.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = post.Id }, await ToDetailResponseAsync(post));
    }

    [HttpPut("{id:guid}")]
    [Authorize]
    public async Task<ActionResult<PostDetailResponse>> Update(Guid id, UpsertPostRequest request)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var post = await dbContext.Posts
            .Include(item => item.PostTags)
                .ThenInclude(postTag => postTag.Tag)
            .SingleOrDefaultAsync(item => item.Id == id);
        if (post is null)
        {
            return NotFound();
        }

        if (post.AuthorId != GetRequiredUserId())
        {
            return Forbid();
        }

        var wasPublished = post.Status == PostStatus.Published;
        var embedInfo = GetEmbedInfo(request);

        post.Kind = request.Kind;
        post.Title = NormalizeNullable(request.Title);
        post.Summary = NormalizeNullable(request.Summary);
        post.BodyMarkdown = request.BodyMarkdown.Trim();
        post.EmbedProvider = embedInfo?.Provider;
        post.EmbedUrl = embedInfo?.EmbedUrl;
        post.EmbedId = embedInfo?.EmbedId;
        post.CoverImageUrl = NormalizeNullable(request.CoverImageUrl);
        post.Status = request.Status;
        post.PublishedAt = request.Status == PostStatus.Published
            ? post.PublishedAt ?? DateTimeOffset.UtcNow
            : request.Status == PostStatus.Draft ? null : post.PublishedAt;
        post.UpdatedAt = DateTimeOffset.UtcNow;

        if (!wasPublished && request.Status == PostStatus.Published)
        {
            post.PublishedAt = DateTimeOffset.UtcNow;
        }

        await ReplaceTagsAsync(post, request.Tags);
        await dbContext.SaveChangesAsync();

        return Ok(await ToDetailResponseAsync(post));
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    public async Task<IActionResult> Archive(Guid id)
    {
        var post = await dbContext.Posts.SingleOrDefaultAsync(item => item.Id == id);
        if (post is null)
        {
            return NotFound();
        }

        if (post.AuthorId != GetRequiredUserId())
        {
            return Forbid();
        }

        post.Status = PostStatus.Archived;
        post.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync();
        return NoContent();
    }

    private string GetRequiredUserId()
    {
        return userManager.GetUserId(User) ?? throw new InvalidOperationException("Authenticated user id is missing.");
    }

    private async Task<Post?> LoadPostAsync(Guid id)
    {
        return await dbContext.Posts
            .AsNoTracking()
            .Include(item => item.PostTags)
                .ThenInclude(postTag => postTag.Tag)
            .SingleOrDefaultAsync(item => item.Id == id);
    }

    private static string? ValidateRequest(UpsertPostRequest request)
    {
        if (!Enum.IsDefined(request.Kind) || !Enum.IsDefined(request.Status))
        {
            return "內容類型或狀態不正確。";
        }

        if (request.Kind == PostKind.Article && string.IsNullOrWhiteSpace(request.Title))
        {
            return "文章需要標題。";
        }

        if (request.Kind == PostKind.Vlog)
        {
            if (string.IsNullOrWhiteSpace(request.Title))
            {
                return "Vlog 需要標題。";
            }

            if (!VideoEmbedParser.TryParse(request.EmbedUrl, out _))
            {
                return "Vlog 只支援有效的 YouTube 或 Vimeo URL。";
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.EmbedUrl))
        {
            return "只有 Vlog 可以設定影片嵌入 URL。";
        }

        if (request.Tags.Any(tag => string.IsNullOrWhiteSpace(tag) || tag.Trim().Length > 80))
        {
            return "標籤長度必須介於 1-80 字元。";
        }

        return null;
    }

    private static VideoEmbedInfo? GetEmbedInfo(UpsertPostRequest request)
    {
        return request.Kind == PostKind.Vlog && VideoEmbedParser.TryParse(request.EmbedUrl, out var embedInfo)
            ? embedInfo
            : null;
    }

    private async Task<string> CreateUniqueSlugAsync(string authorId, string baseSlug)
    {
        var candidate = baseSlug;
        var suffix = 2;
        while (await dbContext.Posts.AnyAsync(post => post.AuthorId == authorId && post.Slug == candidate))
        {
            candidate = $"{baseSlug}-{suffix}";
            suffix++;
        }

        return candidate;
    }

    private async Task ReplaceTagsAsync(Post post, IReadOnlyList<string> tagNames)
    {
        post.PostTags.Clear();
        var normalizedNames = tagNames
            .Select(tag => tag.Trim())
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToList();

        foreach (var tagName in normalizedNames)
        {
            var slug = PostSlugger.CreateBaseSlug(tagName, "tag");
            var tag = await dbContext.Tags.SingleOrDefaultAsync(item => item.Slug == slug);
            if (tag is null)
            {
                tag = new Tag { Name = tagName, Slug = slug };
                dbContext.Tags.Add(tag);
            }

            post.PostTags.Add(new PostTag { Post = post, Tag = tag });
        }
    }

    private async Task<IReadOnlyList<PostListItemResponse>> ToListResponsesAsync(IReadOnlyList<Post> posts)
    {
        var profiles = await LoadProfilesAsync(posts.Select(post => post.AuthorId));
        return posts.Select(post =>
        {
            var author = ToAuthorResponse(profiles.GetValueOrDefault(post.AuthorId), post.AuthorId);
            var tags = GetTags(post);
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
                author,
                tags,
                post.Likes.Count,
                post.Comments.Count(comment => comment.Status == CommentStatus.Visible));
        }).ToList();
    }

    private async Task<PostDetailResponse> ToDetailResponseAsync(Post post)
    {
        var profiles = await LoadProfilesAsync([post.AuthorId]);
        var likeCount = await dbContext.PostLikes.CountAsync(item => item.PostId == post.Id);
        var commentCount = await dbContext.Comments.CountAsync(item => item.PostId == post.Id && item.Status == CommentStatus.Visible);
        return new PostDetailResponse(
            post.Id,
            post.Kind,
            post.Title,
            post.Slug,
            post.Summary,
            post.BodyMarkdown,
            post.CoverImageUrl,
            post.EmbedProvider,
            post.EmbedUrl,
            post.EmbedId,
            post.Status,
            post.PublishedAt,
            post.CreatedAt,
            post.UpdatedAt,
            ToAuthorResponse(profiles.GetValueOrDefault(post.AuthorId), post.AuthorId),
            GetTags(post),
            likeCount,
            commentCount);
    }

    private async Task<Dictionary<string, Profile>> LoadProfilesAsync(IEnumerable<string> userIds)
    {
        var distinctIds = userIds.Distinct().ToList();
        return await dbContext.Profiles
            .AsNoTracking()
            .Where(profile => distinctIds.Contains(profile.UserId))
            .ToDictionaryAsync(profile => profile.UserId);
    }

    private static PostAuthorResponse ToAuthorResponse(Profile? profile, string userId)
    {
        return new PostAuthorResponse(
            userId,
            profile?.Handle ?? "unknown",
            profile?.DisplayName ?? "Unknown user",
            profile?.AvatarUrl);
    }

    private static IReadOnlyList<PostTagResponse> GetTags(Post post)
    {
        return post.PostTags
            .Select(postTag => postTag.Tag)
            .Where(tag => tag is not null && !string.IsNullOrWhiteSpace(tag.Name) && !string.IsNullOrWhiteSpace(tag.Slug))
            .Select(tag => new PostTagResponse(tag!.Name, tag.Slug))
            .ToList();
    }

    private static string? NormalizeNullable(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
