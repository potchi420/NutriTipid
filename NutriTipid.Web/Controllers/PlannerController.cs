using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;

namespace NutriTipid.Web.Controllers;

[Authorize(Roles = AppRoles.Student)]
public class PlannerController : Controller
{
    [HttpGet("planner")]
    public IActionResult Index()
    {
        return View();
    }
}
