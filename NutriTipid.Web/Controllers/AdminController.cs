using Microsoft.AspNetCore.Mvc;

namespace NutriTipid.Web.Controllers;

public class AdminController : Controller
{
    [HttpGet("admin")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet("admin/console")]
    public IActionResult Console()
    {
        return View();
    }

    [HttpGet("admin/users")]
    public IActionResult Users()
    {
        return RedirectPermanent("/admin/console");
    }

    [HttpGet("admin/logs")]
    public IActionResult Logs()
    {
        return RedirectPermanent("/admin/console");
    }
}
