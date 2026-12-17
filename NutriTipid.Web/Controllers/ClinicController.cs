using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;

namespace NutriTipid.Web.Controllers;

[Authorize(Roles = AppRoles.Clinic)]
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
