using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// Weigh-ins in ProgressLog (one row per user per day) and the "switch to hold" goal change. The rules and sentences
/// are in ProgressService. Every method works only on the signed-in student's rows.
/// </summary>
public class WeighInService
{
    private const string ActiveStatus = "Active";
    private const string ArchivedStatus = "Archived";
    private const string NoProfileMessage = "Set up your profile first.";

    private readonly AppDbContext _db;
    private readonly ProgressService _progress;
    private readonly NutritionService _nutrition;

    public WeighInService(AppDbContext db, ProgressService progress, NutritionService nutrition)
    {
        _db = db;
        _progress = progress;
        _nutrition = nutrition;
    }

    public async Task<ProgressDto> GetAsync(int userId)
    {
        var rows = await RowsAsync(userId);
        var profile = await ProfileAsync(userId);
        var input = Input(profile);
        var today = IntakeRules.Today();
        var dto = new ProgressDto
        {
            Today = IntakeRules.Iso(today),
            TargetKg = profile?.TargetKg == null ? null : (double)profile.TargetKg.Value,
            Entries = rows.Select(r => new WeighInDto
            {
                Date = IntakeRules.Iso(r.Date),
                Label = ProgressService.FmtDate(r.Date),
                Kg = r.Kg,
            }).ToList(),
        };
        if (rows.Count > 0 && dto.TargetKg > 0)
        {
            var goal = input?.Goal ?? "lose";
            var target = dto.TargetKg.Value;
            var fc = _progress.Forecast(rows, goal, target);
            var plan = _progress.PlanInfo(input, rows, goal, target);
            dto.Call = _progress.Call(rows, fc, goal, target, plan);
            dto.Note = _progress.Note(rows, fc, goal, target, today);
        }
        return dto;
    }

    /// <summary>Replace the latest weigh-in while it is 6 days old or less, else add one dated today.</summary>
    public async Task<ApiResult> SaveAsync(int userId, WeighInRequest req)
    {
        var raw = req.Kg ?? double.NaN;
        if (!(raw >= ProgressService.MinKg && raw <= ProgressService.MaxKg))
        {
            return ApiResult.Fail(ProgressService.RangeMessage, "kg");
        }
        var kg = ProgressService.Round1(raw);

        var rows = await RowsAsync(userId);
        var today = IntakeRules.Today();
        var jump = ProgressService.Jump(rows, today, kg);
        if (jump > 2 && !req.Confirmed)
        {
            var refused = ApiResult.Fail(ProgressService.JumpMessage(jump), "confirm");
            refused.Data = await GetAsync(userId);
            return refused;
        }

        var updating = ProgressService.IsUpdate(rows, today);
        var date = updating ? rows[rows.Count - 1].Date : today;
        var row = await _db.ProgressLogs.FirstOrDefaultAsync(p => p.UserId == userId && p.LogDate == date);
        if (row == null)
        {
            row = new ProgressLog { UserId = userId, LogDate = date };
            _db.ProgressLogs.Add(row);
        }
        row.WeightKg = (decimal)kg;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(ProgressService.SavedMessage(updating, date), await GetAsync(userId));
    }

    /// <summary>Goal to hold: CalorieGoal Maintain, a new CalorieTarget, and the active plan archived.</summary>
    public async Task<ApiResult> HoldAsync(int userId)
    {
        var profile = await _db.UserProfiles
            .Include(p => p.ActivityLevel)
            .FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile == null) return ApiResult.Fail(NoProfileMessage);

        var input = Input(profile)! with { Goal = "hold" };
        profile.CalorieGoal = ProfileMapper.GoalToDb("hold");
        profile.CalorieTarget = _nutrition.KcalTarget(input);

        var active = await _db.MealPlans.Where(p => p.UserId == userId && p.Status == ActiveStatus).ToListAsync();
        foreach (var plan in active)
        {
            plan.Status = ArchivedStatus;
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(string.Empty, await GetAsync(userId));
    }

    /// <summary>The student's weigh-ins, oldest first.</summary>
    private async Task<List<WeighIn>> RowsAsync(int userId)
    {
        var logs = await _db.ProgressLogs.AsNoTracking()
            .Where(p => p.UserId == userId && p.WeightKg != null)
            .OrderBy(p => p.LogDate)
            .ToListAsync();
        return logs.Select(p => new WeighIn(p.LogDate, (double)p.WeightKg!.Value)).ToList();
    }

    private async Task<UserProfile?> ProfileAsync(int userId)
    {
        return await _db.UserProfiles.AsNoTracking()
            .Include(p => p.ActivityLevel)
            .FirstOrDefaultAsync(p => p.UserId == userId);
    }

    private static ProfileInput? Input(UserProfile? p)
    {
        if (p == null) return null;
        return new ProfileInput(
            Age: p.Age,
            Sex: ProfileMapper.SexCodeFromDb(p.Sex),
            Weight: (double)p.WeightKg,
            Height: (double)p.HeightCm,
            Activity: ProfileMapper.FactorText(p.ActivityLevel.Factor),
            Goal: ProfileMapper.GoalFromDb(p.CalorieGoal),
            TargetKg: p.TargetKg == null ? double.NaN : (double)p.TargetKg.Value);
    }
}
