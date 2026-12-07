using System.ComponentModel.DataAnnotations;

namespace SocialApp.Application.Auth;

public class RegisterRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [StringLength(32, MinimumLength = 3)]
    public string Handle { get; set; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 1)]
    public string DisplayName { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; } = true;
}

public record CurrentUserResponse(
    string Id,
    string Email,
    string Handle,
    string DisplayName,
    string? Bio,
    string? AvatarUrl);

public record ExternalProviderResponse(string Name, string? DisplayName);
