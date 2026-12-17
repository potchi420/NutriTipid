using Microsoft.AspNetCore.Mvc;

namespace NutriTipid.Web.Controllers;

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
