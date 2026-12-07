using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SocialApp.Application.Posts;
using SocialApp.Domain.Enums;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.Controllers;

[ApiController]
[Route("api/tags")]
public class TagsController(ApplicationDbContext dbContext) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<TagSummaryResponse>>> GetTags([FromQuery] int take = 100)
    {
        take = Math.Clamp(take, 1, 200);
        var tagCounts = await dbContext.PostTags
            .AsNoTracking()
            .Where(postTag => postTag.Post!.Status == PostStatus.Published)
            .GroupBy(postTag => postTag.TagId)
            .Select(group => new { TagId = group.Key, PostCount = group.Count() })
            .ToListAsync();

        var tagIds = tagCounts.Select(item => item.TagId).ToList();
        var tagEntities = await dbContext.Tags
            .AsNoTracking()
            .Where(tag => tagIds.Contains(tag.Id))
            .ToListAsync();

        var tags = tagEntities
            .Select(tag => new TagSummaryResponse(
                tag.Name,
                tag.Slug,
                tagCounts.Single(item => item.TagId == tag.Id).PostCount))
            .OrderByDescending(tag => tag.PostCount)
            .ThenBy(tag => tag.Name)
            .Take(take)
            .ToList();

        return Ok(tags);
    }
}
