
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
public class GenresController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHttpClientFactory _httpClientFactory;

    private static readonly ConcurrentDictionary<int, CachedGenres> GenresCache = new();

    public GenresController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _userManager = userManager;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<IActionResult> Index(string? genre)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        var libraryGames = await _context.UserSteamGames
            .Where(x => x.UserId == user.Id)
            .OrderBy(x => x.Name)
            .ToListAsync();

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(30);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 Hrumka/1.0");

        using var semaphore = new SemaphoreSlim(5);

        var games = await Task.WhenAll(libraryGames.Select(async game =>
        {
            var gameGenres = await GetSteamGenresAsync(game.AppId, client, semaphore);

            return new SteamGenreGameViewModel
            {
                AppId = game.AppId,
                GameName = game.Name,
                ImageUrl = $"https://cdn.cloudflare.steamstatic.com/steam/apps/{game.AppId}/header.jpg",
                Genres = gameGenres
            };
        }));

        var allGames = games.ToList();

        var availableGenres = allGames
            .SelectMany(x => x.Genres)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();

        var selectedGenre = availableGenres.FirstOrDefault(
            x => string.Equals(x, genre, StringComparison.OrdinalIgnoreCase));

        var filteredGames = string.IsNullOrWhiteSpace(selectedGenre)
            ? allGames
            : allGames
                .Where(x => x.Genres.Contains(selectedGenre, StringComparer.OrdinalIgnoreCase))
                .ToList();

        var model = new SteamGenresViewModel
        {
            Games = filteredGames,
            Genres = availableGenres,
            SelectedGenre = selectedGenre
        };

        return View(model);
    }

    private static async Task<List<string>> GetSteamGenresAsync(
        int appId,
        HttpClient client,
        SemaphoreSlim semaphore)
    {
        if (GenresCache.TryGetValue(appId, out var cached)
            && cached.ExpiresAtUtc > DateTime.UtcNow)
        {
            return cached.Genres;
        }

        await semaphore.WaitAsync();

        try
        {
            if (GenresCache.TryGetValue(appId, out cached)
                && cached.ExpiresAtUtc > DateTime.UtcNow)
            {
                return cached.Genres;
            }

            var url = $"https://store.steampowered.com/api/appdetails?appids={appId}&cc=bg&l=english";

            var response = await client.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                return new List<string>();
            }

            var content = await response.Content.ReadAsStringAsync();

            using var document = JsonDocument.Parse(content);

            if (!document.RootElement.TryGetProperty(appId.ToString(), out var app)
                || !app.TryGetProperty("success", out var success)
                || success.ValueKind != JsonValueKind.True
                || !app.TryGetProperty("data", out var data)
                || !data.TryGetProperty("genres", out var genresElement)
                || genresElement.ValueKind != JsonValueKind.Array)
            {
                return new List<string>();
            }

            var genres = genresElement
                .EnumerateArray()
                .Where(x => x.TryGetProperty("description", out var description)
                    && description.ValueKind == JsonValueKind.String)
                .Select(x => x.GetProperty("description").GetString())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            GenresCache[appId] = new CachedGenres(
                genres,
                DateTime.UtcNow.AddHours(12));

            return genres;
        }
        catch (HttpRequestException)
        {
            return new List<string>();
        }
        catch (TaskCanceledException)
        {
            return new List<string>();
        }
        catch (JsonException)
        {
            return new List<string>();
        }
        finally
        {
            semaphore.Release();
        }
    }

    private sealed record CachedGenres(
        List<string> Genres,
        DateTime ExpiresAtUtc);

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var genre = await _context.Genres
            .FirstOrDefaultAsync(m => m.Id == id);

        if (genre == null)
        {
            return NotFound();
        }

        return View(genre);
    }

    public IActionResult Create()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Id,Name,Description,GameGenres,UserPreferredGenres")] Genre genre)
    {
        if (ModelState.IsValid)
        {
            _context.Add(genre);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        return View(genre);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var genre = await _context.Genres.FindAsync(id);

        if (genre == null)
        {
            return NotFound();
        }

        return View(genre);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int? id,
        [Bind("Id,Name,Description,GameGenres,UserPreferredGenres")] Genre genre)
    {
        if (id != genre.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(genre);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!GenreExists(genre.Id))
                {
                    return NotFound();
                }

                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        return View(genre);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var genre = await _context.Genres
            .FirstOrDefaultAsync(m => m.Id == id);

        if (genre == null)
        {
            return NotFound();
        }

        return View(genre);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var genre = await _context.Genres.FindAsync(id);

        if (genre != null)
        {
            _context.Genres.Remove(genre);
        }

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    private bool GenreExists(int? id)
    {
        return _context.Genres.Any(e => e.Id == id);
    }
}
