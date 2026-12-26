using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// The admin console's account work: list and search, change role, deactivate or activate, soft-delete. Every change that
/// must reach a signed-in browser also updates the security stamp, so the cookie is revalidated within a minute
/// (see Program.cs) and an inactive or removed account is signed out. An admin cannot do these to their own account.
/// </summary>
public class AccountAdminService
{
    private const int LogLimit = 200;

    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;

    public AccountAdminService(AppDbContext db, UserManager<AppUser> users)
    {
        _db = db;
        _users = users;
    }

    /// <summary>Plans of the last seven days by who built them, and how long the optimizer took.</summary>
    public async Task<OptimizerStatus> PlanStatsAsync()
    {
        var since = DateTime.UtcNow.AddDays(-7);
        var rows = await _db.MealPlans.AsNoTracking().Where(p => p.CreatedAt >= since && p.Solver != null)
            .Select(p => new { p.Solver, p.SolveMs }).ToListAsync();
        var times = rows.Where(r => r.SolveMs != null).Select(r => r.SolveMs!.Value).ToList();
        return new OptimizerStatus
        {
            Milp = rows.Count(r => r.Solver == PlannerService.MilpSolver),
            Local = rows.Count(r => r.Solver == PlannerService.LocalSolver),
            Seconds = times.Count > 0 ? Math.Round(times.Average() / 1000, 1) : null,
        };
    }

    /// <summary>All accounts (removed ones flagged, the console hides them) filtered by the search text, oldest first.</summary>
    public async Task<List<AccountRow>> ListAsync(string? query, int actorId)
    {
        var users = await _db.Users.AsNoTracking().OrderBy(u => u.CreatedAt).ThenBy(u => u.Id).ToListAsync();
        var roleRows = await (from ur in _db.UserRoles
                              join r in _db.Roles on ur.RoleId equals r.Id
                              select new { ur.UserId, RoleName = r.Name }).ToListAsync();

        var rows = new List<AccountRow>();
        foreach (var u in users)
        {
            var role = AccountRules.PrimaryRole(roleRows.Where(x => x.UserId == u.Id).Select(x => x.RoleName));
            var email = u.Email ?? u.UserName ?? string.Empty;
            var name = AccountRules.DisplayName(u.DisplayName, email);
            var label = AccountRules.RoleLabel(role);
            if (!AccountRules.Matches(name, email, label, query))
            {
                continue;
            }
            rows.Add(new AccountRow
            {
                Id = u.Id,
                Name = name,
                Email = email,
                Role = label,
                RoleKey = role,
                Active = u.IsActive,
                Confirmed = u.EmailConfirmed,
                Removed = u.RemovedAt != null,
                CreatedAt = u.CreatedAt,
                Self = u.Id == actorId,
            });
        }
        return rows;
    }

    /// <summary>Give an account exactly one role. Takes effect at the next sign-in: the stamp change signs old cookies out.</summary>
    public async Task<ApiResult> SetRoleAsync(int targetId, string? roleInput, int actorId)
    {
        var role = AccountRules.RoleFromInput(roleInput);
        if (role == null)
        {
            return ApiResult.Fail(AccountRules.UnknownRoleMessage, "role");
        }
        var self = AccountRules.SelfRoleError(actorId, targetId, role);
        if (self != null)
        {
            return ApiResult.Fail(self, "role");
        }
        var user = await _users.FindByIdAsync(targetId.ToString());
        if (user == null || user.RemovedAt != null)
        {
            return ApiResult.Fail(AccountRules.GoneMessage);
        }

        var current = await _users.GetRolesAsync(user);
        if (current.Count == 1 && current[0] == role)
        {
            return ApiResult.Success("Role unchanged.", await ListAsync(null, actorId));
        }
        if (!user.EmailConfirmed)
        {
            return ApiResult.Fail("This account has not confirmed its email yet.", "role");
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        if (current.Count > 0)
        {
            var removed = await _users.RemoveFromRolesAsync(user, current);
            if (!removed.Succeeded)
            {
                return ApiResult.Fail(FoodBoardService.GenericMessage);
            }
        }
        var added = await _users.AddToRoleAsync(user, role);
        if (!added.Succeeded)
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        var stamped = await _users.UpdateSecurityStampAsync(user);
        if (!stamped.Succeeded)
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        await tx.CommitAsync();
        return ApiResult.Success("Role saved.", await ListAsync(null, actorId));
    }

    /// <summary>Deactivate or activate an account. Deactivating also changes the security stamp so open sessions end.</summary>
    public async Task<ApiResult> SetActiveAsync(int targetId, bool active, int actorId)
    {
        if (!active)
        {
            var self = AccountRules.SelfDeactivateError(actorId, targetId);
            if (self != null)
            {
                return ApiResult.Fail(self);
            }
        }
        var user = await _users.FindByIdAsync(targetId.ToString());
        if (user == null)
        {
            return ApiResult.Fail(AccountRules.GoneMessage);
        }
        if (user.RemovedAt != null)
        {
            return ApiResult.Fail(active ? AccountRules.RemovedActivateMessage : AccountRules.GoneMessage);
        }

        if (user.IsActive != active)
        {
            user.IsActive = active;
            var saved = await _users.UpdateAsync(user);
            if (!saved.Succeeded)
            {
                return ApiResult.Fail(FoodBoardService.GenericMessage);
            }
            if (!active)
            {
                var stamped = await _users.UpdateSecurityStampAsync(user);
                if (!stamped.Succeeded)
                {
                    return ApiResult.Fail(FoodBoardService.GenericMessage);
                }
            }
        }
        return ApiResult.Success(active ? "Account activated." : "Account deactivated.", await ListAsync(null, actorId));
    }

    /// <summary>Soft delete: RemovedAt is set, the row and everything linked to it stay. The browser asks for confirmation first.</summary>
    public async Task<ApiResult> RemoveAsync(int targetId, int actorId)
    {
        var self = AccountRules.SelfRemoveError(actorId, targetId);
        if (self != null)
        {
            return ApiResult.Fail(self);
        }
        var user = await _users.FindByIdAsync(targetId.ToString());
        if (user == null)
        {
            return ApiResult.Fail(AccountRules.GoneMessage);
        }

        if (user.RemovedAt == null)
        {
            user.RemovedAt = DateTime.UtcNow;
            var saved = await _users.UpdateAsync(user);
            if (!saved.Succeeded)
            {
                return ApiResult.Fail(FoodBoardService.GenericMessage);
            }
            var stamped = await _users.UpdateSecurityStampAsync(user);
            if (!stamped.Succeeded)
            {
                return ApiResult.Fail(FoodBoardService.GenericMessage);
            }
        }
        return ApiResult.Success("Account deleted.", await ListAsync(null, actorId));
    }

    /// <summary>Newest first: the price history trail and the clinic's access log, for the console's two side panels.</summary>
    public async Task<LogsData> LogsAsync()
    {
        var data = new LogsData();

        data.PriceHistory = await _db.PriceHistories
            .AsNoTracking()
            .OrderByDescending(p => p.UpdatedAt)
            .ThenByDescending(p => p.PriceId)
            .Take(LogLimit)
            .Select(p => new PriceLogRow
            {
                Food = p.Food.Name,
                Old = p.OldPrice,
                New = p.NewPrice,
                By = p.UpdatedByUser.Email ?? p.UpdatedByUser.UserName ?? string.Empty,
                At = p.UpdatedAt,
            })
            .ToListAsync();

        data.Access = await _db.AccessLogs
            .AsNoTracking()
            .OrderByDescending(a => a.AccessedAt)
            .ThenByDescending(a => a.AccessId)
            .Take(LogLimit)
            .Select(a => new AccessLogRow
            {
                Patient = a.ViewedUser.DisplayName ?? a.ViewedUser.Email ?? string.Empty,
                Action = a.Action,
                Viewer = a.Viewer.DisplayName ?? a.Viewer.Email ?? string.Empty,
                At = a.AccessedAt,
            })
            .ToListAsync();

        return data;
    }
}
