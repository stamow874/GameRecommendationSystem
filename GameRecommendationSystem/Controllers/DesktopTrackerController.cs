
using System.Security.Cryptography;
using System.Text;
using GameRecommendationSystem.Data;
using GameRecommendationSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameRecommendationSystem.Controllers;

[ApiController]
[Route("api/desktop-tracker")]
public class DesktopTrackerController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DesktopTrackerController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [HttpPost("pairing-code")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePairingCode()
    {
        var userId = _userManager.GetUserId(User);

        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var code = RandomNumberGenerator
            .GetInt32(0, 100_000_000)
            .ToString("D8");

        var now = DateTime.UtcNow;

        var pairingCode = new DesktopTrackerPairingCode
        {
            UserId = userId,
            CodeHash = HashValue(code),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(5)
        };

        _context.DesktopTrackerPairingCodes.Add(pairingCode);

        await _context.SaveChangesAsync();

        return Ok(new
        {
            code,
            expiresAt = pairingCode.ExpiresAt
        });
    }

    [HttpPost("connect")]
    [AllowAnonymous]
    public async Task<IActionResult> Connect(
        [FromBody] ConnectRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code) ||
            string.IsNullOrWhiteSpace(request.DeviceName))
        {
            return BadRequest(new
            {
                message = "Необходим е код и име на устройството."
            });
        }

        var code = request.Code.Trim();
        var deviceName = request.DeviceName.Trim();

        if (code.Length != 8 ||
            !code.All(char.IsDigit) ||
            deviceName.Length > 100)
        {
            return BadRequest(new
            {
                message = "Невалидни данни."
            });
        }

        var now = DateTime.UtcNow;
        var codeHash = HashValue(code);
        var token = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        var pairingCode = await _context.DesktopTrackerPairingCodes
            .SingleOrDefaultAsync(x =>
                x.CodeHash == codeHash &&
                x.UsedAt == null &&
                x.ExpiresAt > now);

        if (pairingCode == null)
        {
            await transaction.RollbackAsync();

            return BadRequest(new
            {
                message = "Кодът е невалиден, изтекъл или вече използван."
            });
        }

        pairingCode.UsedAt = now;

        var device = new DesktopTrackerDevice
        {
            UserId = pairingCode.UserId,
            DeviceName = deviceName,
            TokenHash = HashValue(token),
            CreatedAt = now
        };

        _context.DesktopTrackerDevices.Add(device);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            token,
            deviceName = device.DeviceName
        });
    }

    private static string HashValue(string value)
    {
        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(value));

        return Convert.ToHexString(bytes);
    }

    public sealed class ConnectRequest
    {
        public string Code { get; set; } = string.Empty;

        public string DeviceName { get; set; } = string.Empty;
    }
}
