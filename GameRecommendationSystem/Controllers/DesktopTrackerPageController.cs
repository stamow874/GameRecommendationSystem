
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameRecommendationSystem.Controllers;

[Authorize]
[Route("DesktopTracker")]
public class DesktopTrackerPageController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        return View();
    }
}
