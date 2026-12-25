using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// Planner page and its JSON API. Every POST needs the antiforgery token in the RequestVerificationToken header.
/// </summary>
[Authorize(Roles = AppRoles.Student)]
public class PlannerController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly PlannerService _planner;

    public PlannerController(UserManager<AppUser> users, PlannerService planner)
    {
        _users = users;
        _planner = planner;
    }

    [HttpGet("planner")]
    public IActionResult Index()
    {
        return View();
    }

    // ---------- JSON API ----------

    /// <summary>The active plan, 404 when there is none (or it no longer fits the board).</summary>
    [HttpGet("api/planner/current")]
    public async Task<IActionResult> Current([FromQuery] PlannerRequest req)
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        var week = await _planner.GetCurrentAsync(me.Id, req);
        return week == null ? NotFound() : Json(week);
    }

    [HttpPost("api/planner/generate")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Generate([FromBody] GenerateRequest? req)
    {
        return RunAsync(id => _planner.GenerateAsync(id, req ?? new GenerateRequest()));
    }

    /// <summary>The swap drawer's list for one meal (day 0 to 6, slot 1 to 4).</summary>
    [HttpGet("api/planner/swap")]
    public async Task<IActionResult> SwapOptions(int day, int slot, [FromQuery] PlannerRequest req)
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        var options = await _planner.GetSwapOptionsAsync(me.Id, day, slot, req);
        return options == null ? NotFound() : Json(options);
    }

    [HttpPost("api/planner/swap")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Swap([FromBody] SwapRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _planner.SwapAsync(id, req));
    }

    [HttpPost("api/planner/breakfast")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Breakfast([FromBody] BreakfastRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _planner.SetBreakfastAsync(id, req));
    }

    /// <summary>Keep a meal when the week is rebuilt, or let it go.</summary>
    [HttpPost("api/planner/keep")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Keep([FromBody] KeepRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _planner.KeepAsync(id, req));
    }

    /// <summary>"I don't like this dish" and showing it again.</summary>
    [HttpPost("api/planner/hide")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Hide([FromBody] HideRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _planner.HideAsync(id, req));
    }

    /// <summary>"I only have this much today", or back to the usual budget.</summary>
    [HttpPost("api/planner/today")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Today([FromBody] TodayBudgetRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _planner.SetTodayBudgetAsync(id, req));
    }

    /// <summary>A dish of today that was not available: replaced for today and reported to the admin.</summary>
    [HttpPost("api/planner/unavailable")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Unavailable([FromBody] UnavailableRequest? req)
    {
        return req == null ? Task.FromResult(Failed()) : RunAsync(id => _planner.ReportUnavailableAsync(id, req));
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
