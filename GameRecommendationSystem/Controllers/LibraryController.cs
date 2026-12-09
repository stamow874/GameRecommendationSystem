
using System.Text.Json;
using GameRecommendationSystem.Data;
using GameRecommendationSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameRecommendationSystem.Controllers;

[Authorize]
public class LibraryController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHttpClientFactory _httpClientFactory;

    public LibraryController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IHttpClientFactory httpClientFactory)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        var games = await _dbContext.UserSteamGames
            .Where(x => x.UserId == user.Id)
            .OrderByDescending(x => x.PlaytimeForeverMinutes)
            .ThenBy(x => x.Name)
            .ToListAsync();

        var favoriteAppIds = await _dbContext.UserSteamFavorites
            .Where(x => x.UserId == user.Id)
            .Select(x => x.AppId)
            .ToHashSetAsync();

        var model = new LibraryViewModel
        {
            Games = games,
            FavoriteAppIds = favoriteAppIds
        };

        return View(model);
    }

    public async Task<IActionResult> RecentlyPlayed()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        var twoWeeksAgo = DateTime.UtcNow.AddDays(-14);

        var games = await _dbContext.UserSteamGames
            .Where(x => x.UserId == user.Id
                && x.LastPlayedAt.HasValue
                && x.LastPlayedAt.Value >= twoWeeksAgo)
            .OrderByDescending(x => x.LastPlayedAt)
            .ToListAsync();

        return View(games);
    }

    public async Task<IActionResult> Details(int id)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        var game = await _dbContext.UserSteamGames
            .FirstOrDefaultAsync(x => x.AppId == id && x.UserId == user.Id);

        if (game == null)
        {
            return NotFound();
        }

        var model = new SteamReviewViewModel
        {
            AppId = game.AppId,
            GameName = game.Name,
            ImageUrl = $"https://cdn.cloudflare.steamstatic.com/steam/apps/{game.AppId}/header.jpg"
        };

        try
        {
            var requestData = new
            {
                appid = game.AppId,
                filter = "recent",
                language = "all",
                review_type = "all",
                purchase_type = "all",
                num_per_page = 20,
                cursor = "*"
            };

            var json = JsonSerializer.Serialize(requestData);

            var url = "https://api.steampowered.com/IUserReviewsService/GetAppReviews/v1/?input_json="
                + Uri.EscapeDataString(json);

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 Hrumka/1.0");

            var response = await client.GetAsync(url);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                model.ErrorMessage = $"Steam върна HTTP грешка: {(int)response.StatusCode} ({response.StatusCode}).";
                return View(model);
            }

            using var document = JsonDocument.Parse(responseContent);

            if (!document.RootElement.TryGetProperty("response", out var root))
            {
                model.ErrorMessage = "Steam върна неочакван формат на данните.";
                return View(model);
            }

            if (root.TryGetProperty("query_summary", out var summary))
            {
                model.TotalReviews = GetInt(summary, "total_reviews");
                model.TotalPositive = GetInt(summary, "total_positive");
                model.TotalNegative = GetInt(summary, "total_negative");
                model.ReviewScoreDescription = GetString(summary, "review_score_desc");
            }

            if (root.TryGetProperty("reviews", out var reviews)
                && reviews.ValueKind == JsonValueKind.Array)
            {
                foreach (var review in reviews.EnumerateArray())
                {
                    var item = new SteamReviewItemViewModel
                    {
                        Review = GetString(review, "review") ?? string.Empty,
                        VotedUp = GetBool(review, "voted_up"),
                        VotesUp = GetInt(review, "votes_up"),
                        Language = GetString(review, "language") ?? string.Empty
                    };

                    if (review.TryGetProperty("timestamp_created", out var timestamp)
                        && timestamp.TryGetInt64(out var unixTime))
                    {
                        item.DateCreated = DateTimeOffset
                            .FromUnixTimeSeconds(unixTime)
                            .UtcDateTime;
                    }

                    if (review.TryGetProperty("author", out var author))
                    {
                        item.PlaytimeForever = GetInt(author, "playtime_forever");
                        item.PlaytimeAtReview = GetInt(author, "playtime_at_review");
                    }

                    model.Reviews.Add(item);
                }
            }

            if (model.Reviews.Count == 0)
            {
                model.ErrorMessage = "Няма намерени публични Steam ревюта за тази игра.";
            }
        }
        catch (HttpRequestException)
        {
            model.ErrorMessage = "Възникна проблем при свързването със Steam. Опитай отново по-късно.";
        }
        catch (TaskCanceledException)
        {
            model.ErrorMessage = "Връзката със Steam отне твърде много време. Опитай отново.";
        }
        catch (JsonException ex)
        {
            model.ErrorMessage = "Грешка при обработката на Steam JSON: " + ex.Message;
        }
        catch (Exception)
        {
            model.ErrorMessage = "Възникна неочаквана грешка при зареждането на ревютата.";
        }

        return View(model);
    }

    private static int GetInt(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out var value))
        {
            return value;
        }

        return 0;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String)
        {
            return property.GetString();
        }

        return null;
    }

    private static bool GetBool(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.True;
    }
}
