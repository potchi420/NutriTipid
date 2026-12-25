using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// Weigh-ins in ProgressLog (one row per user per day) and the "switch to hold" goal change. A weigh-in is also the
/// profile's current weight: it moves the calorie target, and ends a cut or a gain when the target weight is reached.
/// When the goal or the calorie target changes, the active plans are archived and the planner rebuilds the meals still
/// to come. The rules and sentences are in ProgressService and NutritionService. Every method works only on the signed-in student's rows.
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
            Goal = input?.Goal,
            WeightKg = input?.Weight,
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
        var message = ProgressService.JumpMessage(jump);
        if (rows.Count == (ProgressService.IsUpdate(rows, today) ? 1 : 0))
        {
            // no earlier weigh-in to compare with: the profile's weight is the last one known
            var known = (await ProfileAsync(userId))?.WeightKg;
            if (known != null) jump = ProgressService.Round1(Math.Abs(kg - (double)known.Value));
            message = "That is " + ProgressService.Fixed1(jump) + "kg from the weight in your profile.";
        }
        if (jump > 2 && !req.Confirmed)
        {
            var refused = ApiResult.Fail(message, "confirm");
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
        var change = await ApplyWeightAsync(userId, kg);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success((ProgressService.SavedMessage(updating, date) + " " + change).Trim(), await GetAsync(userId));
    }

    /// <summary>
    /// The new weight on the profile, with the goal and calorie target it leads to (not saved yet). Answers with a
    /// sentence when the goal or the target changed, else an empty text.
    /// </summary>
    private async Task<string> ApplyWeightAsync(int userId, double kg)
    {
        var profile = await _db.UserProfiles
            .Include(p => p.ActivityLevel)
            .Include(p => p.HealthConditions).ThenInclude(c => c.Condition)
            .FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile == null) return string.Empty;

        profile.WeightKg = (decimal)kg;
        var input = Input(profile)!;
        var goal = _nutrition.NextGoal(input);
        var target = _nutrition.KcalTarget(input with { Goal = goal });
        var oldGoal = input.Goal;
        var oldTarget = profile.CalorieTarget;
        if (goal == oldGoal && target == oldTarget) return string.Empty;

        profile.CalorieGoal = ProfileMapper.GoalToDb(goal);
        profile.CalorieTarget = target;
        await ArchivePlansAsync(userId);
        return ProgressService.TargetMessage(goal, oldGoal, target, input.TargetKg);
    }

    private async Task ArchivePlansAsync(int userId)
    {
        var active = await _db.MealPlans.Where(p => p.UserId == userId && p.Status == ActiveStatus).ToListAsync();
        foreach (var plan in active) plan.Status = ArchivedStatus;
    }

    /// <summary>Goal to hold: CalorieGoal Maintain, a new CalorieTarget, and the active plan archived.</summary>
    public async Task<ApiResult> HoldAsync(int userId)
    {
        var profile = await _db.UserProfiles
            .Include(p => p.ActivityLevel)
            .Include(p => p.HealthConditions).ThenInclude(c => c.Condition)
            .FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile == null) return ApiResult.Fail(NoProfileMessage);

        var input = Input(profile)! with { Goal = "hold" };
        profile.CalorieGoal = ProfileMapper.GoalToDb("hold");
        profile.CalorieTarget = _nutrition.KcalTarget(input);

        await ArchivePlansAsync(userId);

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
            .Include(p => p.HealthConditions).ThenInclude(c => c.Condition)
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
            TargetKg: p.TargetKg == null ? double.NaN : (double)p.TargetKg.Value,
            Conditions: p.HealthConditions.Select(c => c.Condition.Name).ToList());
    }
}
