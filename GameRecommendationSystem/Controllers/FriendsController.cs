
using GameRecommendationSystem.Data;
using GameRecommendationSystem.Models;
using GameRecommendationSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameRecommendationSystem.Controllers;

[Authorize]
public class FriendsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public FriendsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? searchTerm)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        var model = new FriendsIndexViewModel
        {
            SearchTerm = searchTerm
        };

        var friendships = await _context.UserFriendships
            .Where(x => x.User1Id == currentUser.Id || x.User2Id == currentUser.Id)
            .ToListAsync();

        foreach (var friendship in friendships)
        {
            var friendId = friendship.User1Id == currentUser.Id
                ? friendship.User2Id
                : friendship.User1Id;

            var friend = await _userManager.FindByIdAsync(friendId);

            if (friend != null)
            {
                model.Friends.Add(CreateFriendUserViewModel(friend));
            }
        }

        var incomingRequests = await _context.FriendRequests
            .Where(x => x.ReceiverId == currentUser.Id &&
                        x.Status == FriendRequestStatus.Pending)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        foreach (var request in incomingRequests)
        {
            var sender = await _userManager.FindByIdAsync(request.SenderId);

            if (sender != null)
            {
                model.IncomingRequests.Add(CreateRequestViewModel(request, sender));
            }
        }

        var outgoingRequests = await _context.FriendRequests
            .Where(x => x.SenderId == currentUser.Id &&
                        x.Status == FriendRequestStatus.Pending)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        foreach (var request in outgoingRequests)
        {
            var receiver = await _userManager.FindByIdAsync(request.ReceiverId);

            if (receiver != null)
            {
                model.OutgoingRequests.Add(CreateRequestViewModel(request, receiver));
            }
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();

            var users = await _userManager.Users
                .Where(x => x.Id != currentUser.Id &&
                    ((x.UserName != null && x.UserName.Contains(term)) ||
                     (x.Email != null && x.Email.Contains(term))))
                .OrderBy(x => x.UserName)
                .Take(20)
                .ToListAsync();

            model.SearchResults = users
                .Select(CreateFriendUserViewModel)
                .ToList();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendRequest(string receiverId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        if (string.IsNullOrWhiteSpace(receiverId) || receiverId == currentUser.Id)
        {
            TempData["FriendsMessage"] = "Не можеш да изпратиш покана на себе си.";
            return RedirectToAction(nameof(Index));
        }

        var receiver = await _userManager.FindByIdAsync(receiverId);

        if (receiver == null)
        {
            TempData["FriendsMessage"] = "Потребителят не беше намерен.";
            return RedirectToAction(nameof(Index));
        }

        var friendshipExists = await _context.UserFriendships.AnyAsync(x =>
            (x.User1Id == currentUser.Id && x.User2Id == receiverId) ||
            (x.User1Id == receiverId && x.User2Id == currentUser.Id));

        if (friendshipExists)
        {
            TempData["FriendsMessage"] = "Вече сте приятели.";
            return RedirectToAction(nameof(Index));
        }

        var pendingRequestExists = await _context.FriendRequests.AnyAsync(x =>
            x.Status == FriendRequestStatus.Pending &&
            ((x.SenderId == currentUser.Id && x.ReceiverId == receiverId) ||
             (x.SenderId == receiverId && x.ReceiverId == currentUser.Id)));

        if (pendingRequestExists)
        {
            TempData["FriendsMessage"] = "Вече има изпратена чакаща покана между вас.";
            return RedirectToAction(nameof(Index));
        }

        var request = new FriendRequest
        {
            SenderId = currentUser.Id,
            ReceiverId = receiverId,
            Status = FriendRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _context.FriendRequests.Add(request);
        await _context.SaveChangesAsync();

        TempData["FriendsMessage"] = "Поканата за приятелство е изпратена успешно.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptRequest(int requestId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        var request = await _context.FriendRequests.FirstOrDefaultAsync(x =>
            x.Id == requestId &&
            x.ReceiverId == currentUser.Id &&
            x.Status == FriendRequestStatus.Pending);

        if (request == null)
        {
            TempData["FriendsMessage"] = "Поканата не беше намерена.";
            return RedirectToAction(nameof(Index));
        }

        var userIds = new[] { request.SenderId, request.ReceiverId }
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();

        var friendshipExists = await _context.UserFriendships.AnyAsync(x =>
            x.User1Id == userIds[0] && x.User2Id == userIds[1]);

        request.Status = FriendRequestStatus.Accepted;
        request.RespondedAt = DateTime.UtcNow;

        if (!friendshipExists)
        {
            _context.UserFriendships.Add(new UserFriendship
            {
                User1Id = userIds[0],
                User2Id = userIds[1],
                CreatedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();

        TempData["FriendsMessage"] = "Поканата е приета. Вече сте приятели!";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectRequest(int requestId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        var request = await _context.FriendRequests.FirstOrDefaultAsync(x =>
            x.Id == requestId &&
            x.ReceiverId == currentUser.Id &&
            x.Status == FriendRequestStatus.Pending);

        if (request == null)
        {
            TempData["FriendsMessage"] = "Поканата не беше намерена.";
            return RedirectToAction(nameof(Index));
        }

        request.Status = FriendRequestStatus.Rejected;
        request.RespondedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        TempData["FriendsMessage"] = "Поканата е отказана.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelRequest(int requestId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        var request = await _context.FriendRequests.FirstOrDefaultAsync(x =>
            x.Id == requestId &&
            x.SenderId == currentUser.Id &&
            x.Status == FriendRequestStatus.Pending);

        if (request == null)
        {
            TempData["FriendsMessage"] = "Поканата не беше намерена.";
            return RedirectToAction(nameof(Index));
        }

        _context.FriendRequests.Remove(request);
        await _context.SaveChangesAsync();

        TempData["FriendsMessage"] = "Поканата е отменена.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveFriend(string friendId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        var friendship = await _context.UserFriendships.FirstOrDefaultAsync(x =>
            (x.User1Id == currentUser.Id && x.User2Id == friendId) ||
            (x.User1Id == friendId && x.User2Id == currentUser.Id));

        if (friendship == null)
        {
            TempData["FriendsMessage"] = "Приятелството не беше намерено.";
            return RedirectToAction(nameof(Index));
        }

        _context.UserFriendships.Remove(friendship);
        await _context.SaveChangesAsync();

        TempData["FriendsMessage"] = "Потребителят беше премахнат от приятелите ти.";

        return RedirectToAction(nameof(Index));
    }

    private static FriendUserViewModel CreateFriendUserViewModel(ApplicationUser user)
    {
        return new FriendUserViewModel
        {
            UserId = user.Id,
            UserName = user.UserName ?? "Потребител",
            DisplayName = string.IsNullOrWhiteSpace(user.SteamDisplayName)
                ? user.UserName ?? "Потребител"
                : user.SteamDisplayName,
            SteamConnected = !string.IsNullOrWhiteSpace(user.SteamId)
        };
    }

    private static FriendRequestViewModel CreateRequestViewModel(
        FriendRequest request,
        ApplicationUser user)
    {
        return new FriendRequestViewModel
        {
            Id = request.Id,
            UserId = user.Id,
            UserName = user.UserName ?? "Потребител",
            DisplayName = string.IsNullOrWhiteSpace(user.SteamDisplayName)
                ? user.UserName ?? "Потребител"
                : user.SteamDisplayName,
            CreatedAt = request.CreatedAt
        };
    }
}
