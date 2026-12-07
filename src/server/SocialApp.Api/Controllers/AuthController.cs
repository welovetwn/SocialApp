using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SocialApp.Application.Auth;
using SocialApp.Application.Validation;
using SocialApp.Domain.Entities;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public class AuthController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext dbContext,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<CurrentUserResponse>> Register(RegisterRequest request)
    {
        var handle = HandleValidator.Normalize(request.Handle);
        if (!HandleValidator.IsValid(handle))
        {
            return BadRequest(new { error = "Handle 只能包含 3-32 個小寫英數字或底線。" });
        }

        if (await dbContext.Profiles.AnyAsync(profile => profile.Handle == handle))
        {
            return Conflict(new { error = "這個 handle 已被使用。" });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var user = new ApplicationUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim()
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return BadRequest(new
            {
                error = "註冊失敗。",
                details = createResult.Errors.Select(error => error.Description)
            });
        }

        var profile = new Profile
        {
            UserId = user.Id,
            Handle = handle,
            DisplayName = request.DisplayName.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Profiles.Add(profile);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        await signInManager.SignInAsync(user, isPersistent: true);
        logger.LogInformation("User {UserId} registered with handle {Handle}.", user.Id, handle);

        return CreatedAtAction(nameof(Me), ToCurrentUserResponse(user, profile));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<CurrentUserResponse>> Login(LoginRequest request)
    {
        var result = await signInManager.PasswordSignInAsync(
            request.Email.Trim(),
            request.Password,
            request.RememberMe,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            return Unauthorized(new { error = result.IsLockedOut ? "帳號暫時被鎖定，請稍後再試。" : "Email 或密碼錯誤。" });
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return Unauthorized(new { error = "Email 或密碼錯誤。" });
        }

        var profile = await dbContext.Profiles.SingleOrDefaultAsync(item => item.UserId == user.Id);
        if (profile is null)
        {
            return Problem("找不到使用者 profile。");
        }

        return Ok(ToCurrentUserResponse(user, profile));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<CurrentUserResponse>> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized();
        }

        var profile = await dbContext.Profiles.SingleOrDefaultAsync(item => item.UserId == user.Id);
        if (profile is null)
        {
            return Problem("找不到使用者 profile。");
        }

        return Ok(ToCurrentUserResponse(user, profile));
    }

    [HttpGet("external-providers")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<ExternalProviderResponse>>> GetExternalProviders()
    {
        var schemes = await signInManager.GetExternalAuthenticationSchemesAsync();
        return Ok(schemes.Select(scheme => new ExternalProviderResponse(scheme.Name, scheme.DisplayName)));
    }

    [HttpGet("external/{provider}")]
    [AllowAnonymous]
    public async Task<IActionResult> ExternalLogin(string provider, [FromQuery] string? returnUrl = "/")
    {
        var schemes = await signInManager.GetExternalAuthenticationSchemesAsync();
        var scheme = schemes.SingleOrDefault(item => string.Equals(item.Name, provider, StringComparison.OrdinalIgnoreCase));
        if (scheme is null)
        {
            return BadRequest(new { error = "此第三方登入提供者尚未啟用。" });
        }

        var safeReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : "/";
        var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Auth", new { returnUrl = safeReturnUrl });
        var properties = signInManager.ConfigureExternalAuthenticationProperties(scheme.Name, redirectUrl);
        return Challenge(properties, scheme.Name);
    }

    [HttpGet("external/callback")]
    [AllowAnonymous]
    public async Task<IActionResult> ExternalLoginCallback([FromQuery] string? returnUrl = "/")
    {
        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null)
        {
            logger.LogWarning("External login info was missing during callback.");
            return Redirect("/login?error=external-login-failed");
        }

        var signInResult = await signInManager.ExternalLoginSignInAsync(
            info.LoginProvider,
            info.ProviderKey,
            isPersistent: true,
            bypassTwoFactor: true);

        if (signInResult.IsLockedOut || signInResult.IsNotAllowed)
        {
            return Redirect("/login?error=external-signin-not-allowed");
        }

        if (!signInResult.Succeeded)
        {
            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrWhiteSpace(email))
            {
                return Redirect("/login?error=external-email-required");
            }

            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email
                };

                var createResult = await userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    logger.LogWarning("External user creation failed for {Email}: {Errors}", email, string.Join("; ", createResult.Errors.Select(error => error.Description)));
                    return Redirect("/login?error=external-user-create-failed");
                }

                var profile = new Profile
                {
                    UserId = user.Id,
                    Handle = await GenerateUniqueHandleAsync(email),
                    DisplayName = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email.Split('@')[0],
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                dbContext.Profiles.Add(profile);
                await dbContext.SaveChangesAsync();
            }

            var addLoginResult = await userManager.AddLoginAsync(user, info);
            if (!addLoginResult.Succeeded &&
                !addLoginResult.Errors.Any(error => error.Code.Contains("LoginAlreadyExists", StringComparison.OrdinalIgnoreCase)))
            {
                logger.LogWarning("External login link failed for user {UserId}: {Errors}", user.Id, string.Join("; ", addLoginResult.Errors.Select(error => error.Description)));
                return Redirect("/login?error=external-link-failed");
            }

            await signInManager.SignInAsync(user, isPersistent: true);
        }

        var safeReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : "/";
        return Redirect(safeReturnUrl);
    }

    private async Task<string> GenerateUniqueHandleAsync(string seed)
    {
        var localPart = seed.Split('@')[0].ToLowerInvariant();
        var characters = localPart
            .Select(character => char.IsAsciiLetterOrDigit(character) || character == '_' ? character : '_')
            .ToArray();
        var baseHandle = new string(characters).Trim('_');
        if (baseHandle.Length < 3)
        {
            baseHandle = (baseHandle + "user")[..Math.Min(3, baseHandle.Length + 4)];
        }

        baseHandle = baseHandle[..Math.Min(24, baseHandle.Length)];
        var candidate = baseHandle;

        while (await dbContext.Profiles.AnyAsync(profile => profile.Handle == candidate))
        {
            candidate = $"{baseHandle}_{Guid.NewGuid():N}"[..32];
        }

        return candidate;
    }

    private static CurrentUserResponse ToCurrentUserResponse(ApplicationUser user, Profile profile)
    {
        return new CurrentUserResponse(
            user.Id,
            user.Email ?? string.Empty,
            profile.Handle,
            profile.DisplayName,
            profile.Bio,
            profile.AvatarUrl);
    }
}
