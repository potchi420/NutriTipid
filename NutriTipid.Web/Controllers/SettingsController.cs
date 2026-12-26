using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>Account settings of the signed-in person: name, password, and for students deleting the account and all its data.</summary>
[Authorize]
public class SettingsController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signIn;
    private readonly AppDbContext _db;
    private readonly EmailQueue _emails;
    private readonly EmailOptions _email;

    public SettingsController(UserManager<AppUser> users, SignInManager<AppUser> signIn, AppDbContext db, EmailQueue emails,
        IOptions<EmailOptions> email)
    {
        _users = users;
        _signIn = signIn;
        _db = db;
        _emails = emails;
        _email = email.Value;
    }

    [HttpGet("account")]
    public IActionResult Index() => View();

    [HttpPost("api/account/name")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Name([FromBody] SettingsRequest? req)
    {
        var me = await _users.GetUserAsync(User);
        var name = (req?.Name ?? string.Empty).Trim();
        if (me == null) return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
        if (name.Length == 0) return Json(ApiResult.Fail("Enter your name.", "name"));
        if (name.Length > 100) return Json(ApiResult.Fail("Name is too long. Use 100 characters or fewer.", "name"));
        me.DisplayName = name;
        var saved = await _users.UpdateAsync(me);
        return Json(saved.Succeeded ? ApiResult.Success("Name saved.") : ApiResult.Fail(FoodBoardService.GenericMessage));
    }

    [HttpPost("api/account/password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Password([FromBody] SettingsRequest? req)
    {
        var me = await _users.GetUserAsync(User);
        if (me == null || req == null) return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
        var next = req.NewPassword ?? string.Empty;
        if (next.Length < 6) return Json(ApiResult.Fail("New password needs at least 6 characters.", "newPassword"));
        if (next != req.ConfirmPassword) return Json(ApiResult.Fail("Passwords do not match. Repeat the same one below.", "confirmPassword"));
        var wrong = await PasswordErrorAsync(me, req.Password);
        if (wrong != null) return Json(wrong);

        var changed = await _users.ChangePasswordAsync(me, req.Password!, next);
        if (!changed.Succeeded)
        {
            return Json(ApiResult.Fail(changed.Errors.FirstOrDefault()?.Description ?? FoodBoardService.GenericMessage, "newPassword"));
        }
        // The new stamp ends the other sessions within a minute. This one stays.
        await _signIn.RefreshSignInAsync(me);
        if (_email.Configured)
        {
            _emails.Add(new EmailMessage(me.Email!, "Your NutriTipid password was changed",
                "Hello,\n\nThe password of your NutriTipid account was just changed. If this was not you, reset it from the log in page " +
                "right away and tell the administrator.\n\nNutriTipid"));
        }
        return Json(ApiResult.Success("Password changed. Other devices will be logged out."));
    }

    /// <summary>Deletes the student's row and every row about them for good. Nothing is kept, the access log of their report included.</summary>
    [HttpPost("api/account/delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Delete([FromBody] SettingsRequest? req)
    {
        var me = await _users.GetUserAsync(User);
        if (me == null) return Json(ApiResult.Fail(FoodBoardService.GenericMessage));
        var wrong = await PasswordErrorAsync(me, req?.Password);
        if (wrong != null) return Json(wrong);

        var id = me.Id;
        if (await _db.PriceHistories.AnyAsync(p => p.UpdatedBy == id) || await _db.AccessLogs.AnyAsync(a => a.ViewerId == id))
        {
            return Json(ApiResult.Fail("This account made price changes or clinic views that stay on record. Ask the administrator."));
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        await _db.SwapHistories.Where(x => x.UserId == id).ExecuteDeleteAsync();
        await _db.IntakeLogs.Where(x => x.UserId == id).ExecuteDeleteAsync();
        await _db.MealPlans.Where(x => x.UserId == id).ExecuteDeleteAsync();
        await _db.ProgressLogs.Where(x => x.UserId == id).ExecuteDeleteAsync();
        await _db.AccessLogs.Where(x => x.ViewedUserId == id).ExecuteDeleteAsync();
        await _db.FoodItems.Where(x => x.OwnerUserId == id).ExecuteDeleteAsync();
        // The profile, hidden dishes, day budgets and dish reports go with the account (cascade).
        await _db.Users.Where(x => x.Id == id).ExecuteDeleteAsync();
        await tx.CommitAsync();

        await _signIn.SignOutAsync();
        if (_email.Configured)
        {
            _emails.Add(new EmailMessage(me.Email!, "Your NutriTipid account was deleted",
                "Hello,\n\nYour NutriTipid account and all of its data were deleted, as you asked. This is the last email from us.\n\nNutriTipid"));
        }
        return Json(ApiResult.Success("Your account and its data were deleted."));
    }

    /// <summary>Null when the password is right. Wrong ones count toward the lockout, like at log in.</summary>
    private async Task<ApiResult?> PasswordErrorAsync(AppUser me, string? password)
    {
        if (string.IsNullOrEmpty(password)) return ApiResult.Fail("Enter your current password.", "password");
        if (await _users.IsLockedOutAsync(me)) return ApiResult.Fail("Too many attempts. Try again in a few minutes.", "password");
        if (await _users.CheckPasswordAsync(me, password)) return null;
        await _users.AccessFailedAsync(me);
        return ApiResult.Fail("That is not your current password.", "password");
    }
}
