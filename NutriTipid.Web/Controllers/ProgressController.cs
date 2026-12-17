using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;

namespace NutriTipid.Web.Controllers;

[Authorize(Roles = AppRoles.Student)]
public class ProgressController : Controller
{
    [HttpGet("progress")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet("weight-tracker")]
    public IActionResult WeightTracker()
    {
        return RedirectPermanent("/progress");
    }
}
