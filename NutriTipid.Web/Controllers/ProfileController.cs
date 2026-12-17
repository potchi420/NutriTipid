using Microsoft.AspNetCore.Mvc;

namespace NutriTipid.Web.Controllers;

public class ProfileController : Controller
{
    [HttpGet("onboard")]
    public IActionResult Onboard()
    {
        return View();
    }

    [HttpGet("profiler")]
    public IActionResult Profiler()
    {
        return View();
    }
}
