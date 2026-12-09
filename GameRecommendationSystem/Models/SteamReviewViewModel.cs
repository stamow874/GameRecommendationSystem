
namespace GameRecommendationSystem.Models;

public class SteamReviewViewModel
{
    public int AppId { get; set; }
    public string GameName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public int TotalReviews { get; set; }
    public int TotalPositive { get; set; }
    public int TotalNegative { get; set; }
    public string? ReviewScoreDescription { get; set; }
    public List<SteamReviewItemViewModel> Reviews { get; set; } = new();
    public string? ErrorMessage { get; set; }
}

public class SteamReviewItemViewModel
{
    public string Review { get; set; } = string.Empty;
    public bool VotedUp { get; set; }
    public int VotesUp { get; set; }
    public int PlaytimeForever { get; set; }
    public int PlaytimeAtReview { get; set; }
    public DateTime DateCreated { get; set; }
    public string Language { get; set; } = string.Empty;
}
