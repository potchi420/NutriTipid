using Microsoft.AspNetCore.Mvc;

namespace NutriTipid.Web.Controllers;

public class PlannerController : Controller
{
    [HttpGet("planner")]
    public IActionResult Index()
    {
        return View();
    }
}
