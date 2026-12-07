using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SocialApp.Application.Profiles;
using SocialApp.Application.Validation;
using SocialApp.Domain.Entities;
using SocialApp.Domain.Enums;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.Controllers;

[ApiController]
[Route("api/profiles")]
public class ProfilesController(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet("{handle}")]
    [AllowAnonymous]
    public async Task<ActionResult<ProfileResponse>> GetByHandle(string handle)
    {
        var normalizedHandle = HandleValidator.Normalize(handle);
        var profile = await dbContext.Profiles.SingleOrDefaultAsync(item => item.Handle == normalizedHandle);
        if (profile is null)
        {
            return NotFound();
        }

        return Ok(await ToProfileResponseAsync(profile));
    }

    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<ProfileResponse>> UpdateMe(UpdateProfileRequest request)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var profile = await dbContext.Profiles.SingleOrDefaultAsync(item => item.UserId == userId);
        if (profile is null)
        {
            return Problem("找不到使用者 profile。");
        }

        var normalizedHandle = HandleValidator.Normalize(request.Handle);
        if (!HandleValidator.IsValid(normalizedHandle))
        {
            return BadRequest(new { error = "Handle 只能包含 3-32 個小寫英數字或底線。" });
        }

        var handleInUse = await dbContext.Profiles.AnyAsync(item =>
            item.Handle == normalizedHandle && item.UserId != userId);
        if (handleInUse)
        {
            return Conflict(new { error = "這個 handle 已被使用。" });
        }

        profile.Handle = normalizedHandle;
        profile.DisplayName = request.DisplayName.Trim();
        profile.Bio = string.IsNullOrWhiteSpace(request.Bio) ? null : request.Bio.Trim();
        profile.AvatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl) ? null : request.AvatarUrl.Trim();
        profile.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync();
        return Ok(await ToProfileResponseAsync(profile));
    }

    private async Task<ProfileResponse> ToProfileResponseAsync(Profile profile)
    {
        var followerCount = await dbContext.Follows.CountAsync(item => item.FolloweeId == profile.UserId);
        var followingCount = await dbContext.Follows.CountAsync(item => item.FollowerId == profile.UserId);
        var postCount = await dbContext.Posts.CountAsync(item =>
            item.AuthorId == profile.UserId && item.Status == PostStatus.Published);

        return new ProfileResponse(
            profile.UserId,
            profile.Handle,
            profile.DisplayName,
            profile.Bio,
            profile.AvatarUrl,
            profile.CreatedAt,
            profile.UpdatedAt,
            followerCount,
            followingCount,
            postCount);
    }
}
