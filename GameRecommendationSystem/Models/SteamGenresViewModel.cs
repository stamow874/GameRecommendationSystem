
namespace GameRecommendationSystem.Models;

public class SteamGenresViewModel
{
    public List<SteamGenreGameViewModel> Games { get; set; } = new();
    public List<string> Genres { get; set; } = new();
    public string? SelectedGenre { get; set; }
}

public class SteamGenreGameViewModel
{
    public int AppId { get; set; }
    public string GameName { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public List<string> Genres { get; set; } = new();
}
