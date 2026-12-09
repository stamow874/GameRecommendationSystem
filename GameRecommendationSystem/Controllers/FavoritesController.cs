
using GameRecommendationSystem.Data;
using GameRecommendationSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameRecommendationSystem.Controllers;

[Authorize]
public class FavoritesController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;

    public FavoritesController(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Challenge();
        }

        var favorites = await (
            from favorite in _dbContext.UserSteamFavorites
            join game in _dbContext.UserSteamGames
                on new { favorite.UserId, favorite.AppId }
                equals new { game.UserId, game.AppId }
            where favorite.UserId == user.Id
            orderby favorite.AddedAt descending
            select game
        ).ToListAsync();

        return View(favorites);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int appId)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized();
        }

        var gameExists = await _dbContext.UserSteamGames
            .AnyAsync(x => x.UserId == user.Id && x.AppId == appId);

        if (!gameExists)
        {
            return NotFound();
        }

        var favorite = await _dbContext.UserSteamFavorites
            .FirstOrDefaultAsync(x => x.UserId == user.Id && x.AppId == appId);

        if (favorite == null)
        {
            _dbContext.UserSteamFavorites.Add(new UserSteamFavorite
            {
                UserId = user.Id,
                AppId = appId
            });

            await _dbContext.SaveChangesAsync();

            return Json(new { isFavorite = true });
        }

        _dbContext.UserSteamFavorites.Remove(favorite);
        await _dbContext.SaveChangesAsync();

        return Json(new { isFavorite = false });
    }
}
