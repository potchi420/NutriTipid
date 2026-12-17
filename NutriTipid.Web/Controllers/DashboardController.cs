using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;

namespace NutriTipid.Web.Controllers;

[Authorize(Roles = AppRoles.Student)]
public class DashboardController : Controller
{
    [HttpGet("dashboard")]
    public IActionResult Index()
    {
        return View();
    }
}
