
namespace GameRecommendationSystem.Models;

public class UserSteamFavorite
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public int AppId { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}
