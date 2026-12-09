
namespace GameRecommendationSystem.Models;

public class SteamLibraryPublisherViewModel
{
    public int AppId { get; set; }
    public string GameName { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string Developer { get; set; } = "Няма информация";
    public string Publisher { get; set; } = "Няма информация";
}
