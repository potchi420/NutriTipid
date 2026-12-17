using Microsoft.AspNetCore.Mvc;

namespace NutriTipid.Web.Controllers;

public class AccountController : Controller
{
    [HttpGet("login")]
    public IActionResult Login()
    {
        return View();
    }

    [HttpGet("signup")]
    public IActionResult Signup()
    {
        return View();
    }

    [HttpGet("forgot-password")]
    public IActionResult ForgotPassword()
    {
        return View();
    }
}
