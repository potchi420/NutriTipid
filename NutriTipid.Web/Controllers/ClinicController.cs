using Microsoft.AspNetCore.Mvc;

namespace NutriTipid.Web.Controllers;

public class ClinicController : Controller
{
    [HttpGet("clinic")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet("clinic/patient")]
    public IActionResult Patient()
    {
        return View();
    }
}
