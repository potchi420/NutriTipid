using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// Admin pages (food and price board, console) and their JSON API under /api/admin. Every call answers
/// { ok, message, field, data }. Every POST needs the antiforgery token in the RequestVerificationToken header.
/// </summary>
[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly FoodBoardService _board;
    private readonly AccountAdminService _accounts;
    private readonly OptimizerClient _optimizer;
    private readonly StudyExportService _study;

    public AdminController(UserManager<AppUser> users, FoodBoardService board, AccountAdminService accounts, OptimizerClient optimizer, StudyExportService study)
    {
        _optimizer = optimizer;
        _study = study;
        _users = users;
        _board = board;
        _accounts = accounts;
    }

    [HttpGet("admin")]
    public IActionResult Index()
    {
        return View();
    }

    [HttpGet("admin/console")]
    public IActionResult Console()
    {
        return View();
    }

    /// <summary>Is the Flask optimizer up, and who built the plans of the last seven days.</summary>
    [HttpGet("api/admin/optimizer")]
    public async Task<IActionResult> Optimizer()
    {
        var status = await _accounts.PlanStatsAsync();
        status.Enabled = _optimizer.Enabled;
        status.Online = await _optimizer.OnlineAsync();
        return Json(ApiResult.Success(string.Empty, status));
    }

    // ---------- study export (pseudonymized, students who opted in only) ----------

    [HttpGet("api/admin/study")]
    public async Task<IActionResult> Study()
    {
        return Json(ApiResult.Success(string.Empty, new { students = await _study.CountAsync() }));
    }

    [HttpGet("admin/study/participants.csv")]
    public async Task<IActionResult> StudyParticipants() => Csv(await _study.ParticipantsAsync(), "nutritipid-participants.csv");

    [HttpGet("admin/study/days.csv")]
    public async Task<IActionResult> StudyDays() => Csv(await _study.DaysAsync(), "nutritipid-days.csv");

    private IActionResult Csv(string text, string name)
    {
        Response.Headers.CacheControl = "no-store";
        return File(System.Text.Encoding.UTF8.GetBytes(text), "text/csv", name);
    }

    [HttpGet("admin/users")]
    public IActionResult Users()
    {
        return RedirectPermanent("/admin/console");
    }

    [HttpGet("admin/logs")]
    public IActionResult Logs()
    {
        return RedirectPermanent("/admin/console");
    }

    private int? CurrentAdminId()
    {
        return int.TryParse(_users.GetUserId(User), out var id) ? id : null;
    }

    private async Task<IActionResult> RunAsync(Func<int, Task<ApiResult>> work)
    {
        var adminId = CurrentAdminId();
        if (adminId == null)
        {
            return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
        }
        return Json(await work(adminId.Value));
    }

    // ---------- food and price board ----------

    /// <summary>Every dish (switched-off too) plus the allergen lookup.</summary>
    [HttpGet("api/admin/board")]
    public async Task<IActionResult> GetBoard()
    {
        return Json(ApiResult.Success(string.Empty, await _board.GetBoardAsync()));
    }

    [HttpPost("api/admin/dishes")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDish([FromBody] DishRequest? req)
    {
        return await RunAsync(_ => _board.AddDishAsync(req));
    }

    [HttpPost("api/admin/dishes/{id:int}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditDish(int id, [FromBody] DishRequest? req)
    {
        return await RunAsync(adminId => _board.EditDishAsync(id, req, adminId));
    }

    [HttpPost("api/admin/dishes/{id:int}/price")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPrice(int id, [FromBody] PriceRequest? req)
    {
        return await RunAsync(adminId => _board.SetPriceAsync(id, req?.Price, adminId));
    }

    [HttpPost("api/admin/dishes/{id:int}/active")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDishActive(int id, [FromBody] ActiveRequest? req)
    {
        if (req == null)
        {
            return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
        }
        return await RunAsync(_ => _board.SetActiveAsync(id, req.Active));
    }

    /// <summary>Clears a dish's "not available" reports.</summary>
    [HttpPost("api/admin/dishes/{id:int}/reports/clear")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearReports(int id)
    {
        return await RunAsync(_ => _board.ClearReportsAsync(id));
    }

    [HttpPost("api/admin/allergens")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAllergen([FromBody] NameRequest? req)
    {
        return await RunAsync(_ => _board.AddAllergenAsync(req?.Name));
    }

    [HttpPost("api/admin/allergens/remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAllergen([FromBody] NameRequest? req)
    {
        return await RunAsync(_ => _board.RemoveAllergenAsync(req?.Name));
    }

    // ---------- console ----------

    /// <summary>All accounts (removed ones flagged), optional search text in q.</summary>
    [HttpGet("api/admin/accounts")]
    public async Task<IActionResult> GetAccounts([FromQuery] string? q)
    {
        var adminId = CurrentAdminId();
        if (adminId == null)
        {
            return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
        }
        return Json(ApiResult.Success(string.Empty, await _accounts.ListAsync(q, adminId.Value)));
    }

    [HttpPost("api/admin/accounts/{id:int}/role")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(int id, [FromBody] RoleRequest? req)
    {
        return await RunAsync(adminId => _accounts.SetRoleAsync(id, req?.Role, adminId));
    }

    [HttpPost("api/admin/accounts/{id:int}/active")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAccountActive(int id, [FromBody] ActiveRequest? req)
    {
        if (req == null)
        {
            return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
        }
        return await RunAsync(adminId => _accounts.SetActiveAsync(id, req.Active, adminId));
    }

    [HttpPost("api/admin/accounts/{id:int}/remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAccount(int id)
    {
        return await RunAsync(adminId => _accounts.RemoveAsync(id, adminId));
    }

    /// <summary>Price history and the clinic's access log, newest first.</summary>
    [HttpGet("api/admin/logs")]
    public async Task<IActionResult> GetLogs()
    {
        return Json(ApiResult.Success(string.Empty, await _accounts.LogsAsync()));
    }
}
