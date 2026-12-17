using Microsoft.AspNetCore.Mvc;

namespace NutriTipid.Web.Controllers;

public class DashboardController : Controller
{
    [HttpGet("dashboard")]
    public IActionResult Index()
    {
        return View();
    }
}
