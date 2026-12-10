
namespace GameRecommendationSystem.ViewModels;

public class FriendsIndexViewModel
{
    public string? SearchTerm { get; set; }

    public List<FriendUserViewModel> SearchResults { get; set; } = new();

    public List<FriendUserViewModel> Friends { get; set; } = new();

    public List<FriendRequestViewModel> IncomingRequests { get; set; } = new();

    public List<FriendRequestViewModel> OutgoingRequests { get; set; } = new();
}

public class FriendUserViewModel
{
    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;

    public bool SteamConnected { get; set; }
}

public class FriendRequestViewModel
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}
