using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;

namespace NutriTipid.Web.Controllers;

[Authorize(Roles = AppRoles.Student)]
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
