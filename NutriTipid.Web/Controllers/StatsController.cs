using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>The computed figures as JSON. Student only, always the signed-in student's own rows. Read only.</summary>
[Authorize(Roles = AppRoles.Student)]
public class StatsController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly StatsService _stats;

    public StatsController(UserManager<AppUser> users, StatsService stats)
    {
        _users = users;
        _stats = stats;
    }

    [HttpGet("api/stats")]
    public async Task<IActionResult> Get()
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return Json(await _stats.GetAsync(me.Id));
    }
}
