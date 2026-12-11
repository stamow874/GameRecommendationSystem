
namespace GameRecommendationSystem.Models;

public class DesktopTrackerDevice
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string DeviceName { get; set; } = string.Empty;

    public string TokenHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? LastSeenAt { get; set; }

    public DateTime? RevokedAt { get; set; }
}
