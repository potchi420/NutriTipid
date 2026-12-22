using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// Progress page and its JSON API. Student only, always the signed-in student's own rows. Every POST needs the
/// antiforgery token in the RequestVerificationToken header and answers { ok, message, field, data }.
/// </summary>
[Authorize(Roles = AppRoles.Student)]
public class ProgressController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly WeighInService _weighIns;

    public ProgressController(UserManager<AppUser> users, WeighInService weighIns)
    {
        _users = users;
        _weighIns = weighIns;
    }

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

    // ---------- JSON API ----------

    [HttpGet("api/progress")]
    public async Task<IActionResult> Get()
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return Json(await _weighIns.GetAsync(me.Id));
    }

    [HttpPost("api/progress/weighins")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SaveWeighIn([FromBody] WeighInRequest? req)
    {
        return req == null
            ? Task.FromResult<IActionResult>(Json(ApiResult.Fail(ProgressService.RangeMessage, "kg")))
            : RunAsync(id => _weighIns.SaveAsync(id, req));
    }

    [HttpPost("api/progress/hold")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Hold()
    {
        return RunAsync(id => _weighIns.HoldAsync(id));
    }

    private async Task<IActionResult> RunAsync(Func<int, Task<ApiResult>> work)
    {
        var me = await _users.GetUserAsync(User);
        return me == null ? Json(ApiResult.Fail(FoodBoardService.GenericMessage)) : Json(await work(me.Id));
    }
}
