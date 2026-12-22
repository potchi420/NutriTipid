using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// The dashboard's food log as JSON. Student only, always the signed-in student's own rows. Every POST needs the
/// antiforgery token in the RequestVerificationToken header and answers { ok, message, field, data = the week }.
/// </summary>
[Authorize(Roles = AppRoles.Student)]
public class IntakeController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly IntakeService _intake;

    public IntakeController(UserManager<AppUser> users, IntakeService intake)
    {
        _users = users;
        _intake = intake;
    }

    /// <summary>The current week, or only one day's servings with ?date=yyyy-MM-dd.</summary>
    [HttpGet("api/intake")]
    public async Task<IActionResult> Get(string? date)
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        DateOnly? day = null;
        if (!string.IsNullOrEmpty(date))
        {
            if (!IntakeRules.TryIso(date, out var parsed)) return BadRequest();
            day = parsed;
        }
        Response.Headers.CacheControl = "no-store";
        return Json(await _intake.GetWeekAsync(me.Id, day));
    }

    /// <summary>The student's own foods, for reuse.</summary>
    [HttpGet("api/intake/foods")]
    public async Task<IActionResult> Foods()
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return Json((await _intake.GetWeekAsync(me.Id)).Foods);
    }

    [HttpPost("api/intake")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Add([FromBody] AddIntakeRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _intake.AddAsync(id, req));
    }

    /// <summary>Record planned meals of a day as eaten (one slot, or all).</summary>
    [HttpPost("api/intake/confirm")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Confirm([FromBody] ConfirmRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _intake.ConfirmAsync(id, req));
    }

    [HttpPost("api/intake/unconfirm")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Unconfirm([FromBody] ConfirmRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _intake.UnconfirmAsync(id, req));
    }

    [HttpPost("api/intake/{logId:int}/remove")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Remove(int logId)
    {
        return RunAsync(id => _intake.RemoveAsync(id, logId));
    }

    [HttpPost("api/intake/foods")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> AddFood([FromBody] OwnFoodRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _intake.AddOwnFoodAsync(id, req));
    }

    [HttpPost("api/intake/foods/{foodId:int}/remove")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveFood(int foodId)
    {
        return RunAsync(id => _intake.RemoveOwnFoodAsync(id, foodId));
    }

    private IActionResult Failed()
    {
        return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
    }

    private async Task<IActionResult> RunAsync(Func<int, Task<ApiResult>> work)
    {
        var me = await _users.GetUserAsync(User);
        return me == null ? Failed() : Json(await work(me.Id));
    }
}
