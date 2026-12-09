namespace GameRecommendationSystem.Models;

public class LibraryViewModel
{
    public List<UserSteamGame> Games { get; set; } = new();
    public HashSet<int> FavoriteAppIds { get; set; } = new();
}