using System.ComponentModel.DataAnnotations;

namespace SocialApp.Application.Profiles;

public class UpdateProfileRequest
{
    [Required]
    [StringLength(32, MinimumLength = 3)]
    public string Handle { get; set; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 1)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Bio { get; set; }

    [MaxLength(1000)]
    [Url]
    public string? AvatarUrl { get; set; }
}

public record ProfileResponse(
    string UserId,
    string Handle,
    string DisplayName,
    string? Bio,
    string? AvatarUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int FollowerCount,
    int FollowingCount,
    int PostCount);
