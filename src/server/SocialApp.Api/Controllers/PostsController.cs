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
[Route("api/posts")]
public class PostsController(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<FeedResponse>> GetPublishedPosts(
        [FromQuery] PostKind? kind,
        [FromQuery] string? tag,
        [FromQuery] string? author,
        [FromQuery] string? cursor,
        [FromQuery] string? sort,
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

        var sortPopular = string.Equals(sort, "popular", StringComparison.OrdinalIgnoreCase);
        if (sortPopular)
        {
            var popularRows = await query
                .OrderByDescending(post => post.Likes.Count())
                .ThenByDescending(post => post.PublishedAt)
                .Take(take)
                .Select(PostListProjection.Selector)
                .ToListAsync();
            return Ok(new FeedResponse(await ToListResponsesAsync(popularRows), null));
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

        var rows = await query
            .OrderByDescending(post => post.PublishedAt)
            .ThenByDescending(post => post.Id.ToString().ToLower())
            .Take(take + 1)
            .Select(PostListProjection.Selector)
            .ToListAsync();

        var hasMore = rows.Count > take;
        var page = hasMore ? rows.Take(take).ToList() : rows;
        var nextCursor = hasMore && page.LastOrDefault()?.PublishedAt is { } publishedAt
            ? FeedCursor.Encode(publishedAt, page[^1].Id)
            : null;
        return Ok(new FeedResponse(await ToListResponsesAsync(page), nextCursor));
    }

    [HttpGet("mine")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<PostListItemResponse>>> GetMyPosts()
    {
        var userId = GetRequiredUserId();
        var rows = await dbContext.Posts
            .AsNoTracking()
            .Where(post => post.AuthorId == userId)
            .OrderByDescending(post => post.UpdatedAt)
            .Take(100)
            .Select(PostListProjection.Selector)
            .ToListAsync();

        return Ok(await ToListResponsesAsync(rows));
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
    [EnableRateLimiting("content")]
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
        await SaveChangesWithTagSlugRetryAsync();

        return CreatedAtAction(nameof(GetById), new { id = post.Id }, await ToDetailResponseAsync(post));
    }

    [HttpPut("{id:guid}")]
    [Authorize]
    [EnableRateLimiting("content")]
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
        await SaveChangesWithTagSlugRetryAsync();

        return Ok(await ToDetailResponseAsync(post));
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    [EnableRateLimiting("content")]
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
        var normalized = tagNames
            .Select(tag => tag.Trim())
            .Where(tag => tag.Length > 0)
            .Select(name => new { Name = name, Slug = PostSlugger.CreateBaseSlug(name, "tag") })
            .GroupBy(item => item.Slug)
            .Select(group => group.First())
            .Take(10)
            .ToList();

        var slugs = normalized.Select(item => item.Slug).ToList();
        var tagsBySlug = await dbContext.Tags
            .Where(tag => slugs.Contains(tag.Slug))
            .ToDictionaryAsync(tag => tag.Slug);

        foreach (var item in normalized)
        {
            if (!tagsBySlug.TryGetValue(item.Slug, out var tag))
            {
                tag = new Tag { Name = item.Name, Slug = item.Slug };
                dbContext.Tags.Add(tag);
                tagsBySlug[item.Slug] = tag;
            }

            post.PostTags.Add(new PostTag { Post = post, Tag = tag });
        }
    }

    private async Task SaveChangesWithTagSlugRetryAsync()
    {
        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (IsTagSlugUniqueViolation(exception))
        {
            var postTagSlugs = dbContext.ChangeTracker.Entries<PostTag>()
                .Where(entry => entry.State == EntityState.Added && entry.Entity.Tag is not null)
                .ToDictionary(entry => entry.Entity, entry => entry.Entity.Tag!.Slug);
            var addedTags = dbContext.ChangeTracker.Entries<Tag>()
                .Where(entry => entry.State == EntityState.Added)
                .ToList();
            var slugs = addedTags.Select(entry => entry.Entity.Slug).ToList();
            foreach (var entry in addedTags)
            {
                entry.State = EntityState.Detached;
            }

            var existingTags = await dbContext.Tags
                .Where(tag => slugs.Contains(tag.Slug))
                .ToDictionaryAsync(tag => tag.Slug);
            foreach (var (postTag, slug) in postTagSlugs)
            {
                if (!existingTags.TryGetValue(slug, out var existingTag))
                {
                    continue;
                }

                postTag.Tag = existingTag;
                postTag.TagId = existingTag.Id;
                var postTagEntry = dbContext.Entry(postTag);
                if (postTagEntry.State != EntityState.Added)
                {
                    postTagEntry.State = EntityState.Added;
                }
            }

            await dbContext.SaveChangesAsync();
        }
    }

    private static bool IsTagSlugUniqueViolation(DbUpdateException exception)
    {
        var message = exception.InnerException?.Message ?? exception.Message;
        return message.Contains("IX_Tags_Slug", StringComparison.OrdinalIgnoreCase)
            || (message.Contains("Tags", StringComparison.OrdinalIgnoreCase)
                && message.Contains("Slug", StringComparison.OrdinalIgnoreCase)
                && message.Contains("unique", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<IReadOnlyList<PostListItemResponse>> ToListResponsesAsync(IReadOnlyList<PostListRow> rows)
    {
        var profiles = await LoadProfilesAsync(rows.Select(row => row.AuthorId));
        return rows.Select(row => new PostListItemResponse(
            row.Id,
            row.Kind,
            row.Title,
            row.Slug,
            row.Summary,
            row.CoverImageUrl,
            row.EmbedProvider,
            row.EmbedUrl,
            row.Status,
            row.PublishedAt,
            row.CreatedAt,
            row.UpdatedAt,
            ToAuthorResponse(profiles.GetValueOrDefault(row.AuthorId), row.AuthorId),
            row.Tags,
            row.LikeCount,
            row.CommentCount)).ToList();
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
