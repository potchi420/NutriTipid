using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;

namespace NutriTipid.Web.Controllers;

[Authorize(Roles = AppRoles.Admin)]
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
