using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// Clinic pages and their read-only JSON API. Clinic role only. Students without consent are never listed, and their
/// report is refused.
/// </summary>
[Authorize(Roles = AppRoles.Clinic)]
public class ClinicController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly ClinicService _clinic;

    public ClinicController(UserManager<AppUser> users, ClinicService clinic)
    {
        _users = users;
        _clinic = clinic;
    }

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

    /// <summary>The printable weekly report of a student who shares. Anyone else goes to the patient page, which says why.</summary>
    [HttpGet("clinic/report")]
    public async Task<IActionResult> WeekReport(int p, string? week)
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        Response.Headers.CacheControl = "no-store";
        var report = await _clinic.WeekReportAsync(p, week, me);
        return report == null ? Redirect("/clinic/patient?p=" + p) : View("~/Views/Progress/Report.cshtml", report);
    }

    // ---------- JSON API ----------

    /// <summary>Consented students only, ?q= searches name and email.</summary>
    [HttpGet("api/clinic/patients")]
    public async Task<IActionResult> Patients(string? q)
    {
        Response.Headers.CacheControl = "no-store";
        return Json(await _clinic.ListAsync(q));
    }

    /// <summary>One report. Writes an AccessLog row for every report returned.</summary>
    [HttpGet("api/clinic/patients/{id:int}")]
    public async Task<IActionResult> Report(int id)
    {
        Response.Headers.CacheControl = "no-store";
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        var (report, refused, notFound) = await _clinic.ReportAsync(id, me);
        if (report != null) return Json(report);
        var body = ApiResult.Fail(refused ?? ClinicRules.BlockedMessage);
        return StatusCode(notFound ? StatusCodes.Status404NotFound : StatusCodes.Status403Forbidden, body);
    }

    [HttpGet("api/clinic/log")]
    public async Task<IActionResult> Log()
    {
        Response.Headers.CacheControl = "no-store";
        return Json(await _clinic.RecentLogAsync());
    }
}
