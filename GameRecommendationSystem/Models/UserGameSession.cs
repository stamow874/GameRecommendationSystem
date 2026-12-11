
namespace GameRecommendationSystem.Models;

public class UserGameSession
{
    public int Id { get; set; }

    public Guid TrackerSessionId { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string AppId { get; set; } = string.Empty;

    public string GameName { get; set; } = string.Empty;

    public string ProcessName { get; set; } = string.Empty;

    public string ExecutablePath { get; set; } = string.Empty;

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset EndedAt { get; set; }

    public double DurationSeconds { get; set; }
}
