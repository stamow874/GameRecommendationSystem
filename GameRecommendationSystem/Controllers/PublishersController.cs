
using System.Collections.Concurrent;
using System.Text.Json;
using GameRecommendationSystem.Data;
using GameRecommendationSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameRecommendationSystem.Controllers;

[Authorize]
public class PublishersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHttpClientFactory _httpClientFactory;

    private static readonly ConcurrentDictionary<int, CachedGameDetails> DetailsCache = new();

    public PublishersController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IHttpClientFactory httpClientFactory)
    {
        _context = context;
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

        var games = await _context.UserSteamGames
            .Where(x => x.UserId == user.Id)
            .OrderBy(x => x.Name)
            .ToListAsync();

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(30);

        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 Hrumka/1.0");

        using var semaphore = new SemaphoreSlim(5);

        var gameModels = await Task.WhenAll(games.Select(async game =>
        {
            var details = await GetGameDetailsAsync(game.AppId, client, semaphore);

            return new SteamLibraryPublisherViewModel
            {
                AppId = game.AppId,
                GameName = game.Name,
                ImageUrl = $"https://cdn.cloudflare.steamstatic.com/steam/apps/{game.AppId}/header.jpg",
                Developer = details.Developer,
                Publisher = details.Publisher
            };
        }));

        return View(gameModels.ToList());
    }

    private static async Task<(string Developer, string Publisher)> GetGameDetailsAsync(
        int appId,
        HttpClient client,
        SemaphoreSlim semaphore)
    {
        if (DetailsCache.TryGetValue(appId, out var cached)
            && cached.ExpiresAtUtc > DateTime.UtcNow)
        {
            return (cached.Developer, cached.Publisher);
        }

        await semaphore.WaitAsync();

        try
        {
            if (DetailsCache.TryGetValue(appId, out cached)
                && cached.ExpiresAtUtc > DateTime.UtcNow)
            {
                return (cached.Developer, cached.Publisher);
            }

            var url = $"https://store.steampowered.com/api/appdetails?appids={appId}&cc=bg&l=english";

            var response = await client.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                return ("Няма информация", "Няма информация");
            }

            var content = await response.Content.ReadAsStringAsync();

            using var document = JsonDocument.Parse(content);

            if (!document.RootElement.TryGetProperty(appId.ToString(), out var app)
                || !app.TryGetProperty("success", out var success)
                || success.ValueKind != JsonValueKind.True
                || !app.TryGetProperty("data", out var data))
            {
                return ("Няма информация", "Няма информация");
            }

            var developer = GetArrayValues(data, "developers");
            var publisher = GetArrayValues(data, "publishers");

            var result = new CachedGameDetails(
                string.IsNullOrWhiteSpace(developer) ? "Няма информация" : developer,
                string.IsNullOrWhiteSpace(publisher) ? "Няма информация" : publisher,
                DateTime.UtcNow.AddHours(12));

            DetailsCache[appId] = result;

            return (result.Developer, result.Publisher);
        }
        catch (HttpRequestException)
        {
            return ("Няма информация", "Няма информация");
        }
        catch (TaskCanceledException)
        {
            return ("Няма информация", "Няма информация");
        }
        catch (JsonException)
        {
            return ("Няма информация", "Няма информация");
        }
        finally
        {
            semaphore.Release();
        }
    }

    private static string GetArrayValues(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        return string.Join(", ", property.EnumerateArray()
            .Where(x => x.ValueKind == JsonValueKind.String)
            .Select(x => x.GetString())
            .Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    private sealed record CachedGameDetails(
        string Developer,
        string Publisher,
        DateTime ExpiresAtUtc);

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var publisher = await _context.Publishers
            .FirstOrDefaultAsync(m => m.Id == id);

        if (publisher == null)
        {
            return NotFound();
        }

        return View(publisher);
    }

    public IActionResult Create()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Id,Name,Description,Website,Games")] Publisher publisher)
    {
        if (ModelState.IsValid)
        {
            _context.Add(publisher);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        return View(publisher);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var publisher = await _context.Publishers.FindAsync(id);

        if (publisher == null)
        {
            return NotFound();
        }

        return View(publisher);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int? id,
        [Bind("Id,Name,Description,Website,Games")] Publisher publisher)
    {
        if (id != publisher.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(publisher);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!PublisherExists(publisher.Id))
                {
                    return NotFound();
                }

                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        return View(publisher);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var publisher = await _context.Publishers
            .FirstOrDefaultAsync(m => m.Id == id);

        if (publisher == null)
        {
            return NotFound();
        }

        return View(publisher);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var publisher = await _context.Publishers.FindAsync(id);

        if (publisher != null)
        {
            _context.Publishers.Remove(publisher);
        }

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    private bool PublisherExists(int? id)
    {
        return _context.Publishers.Any(e => e.Id == id);
    }
}
