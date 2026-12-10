namespace GameRecommendationSystem.Models;

public class UserFriendship
{
    public int Id { get; set; }

    public string User1Id { get; set; } = string.Empty;

    public string User2Id { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}