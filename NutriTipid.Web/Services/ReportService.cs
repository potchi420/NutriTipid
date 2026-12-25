using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// The printable weekly report. Every figure comes from StatsService, so the report cannot disagree with the
/// dashboard, the progress page or the clinic view. Read only: who may open whose report is decided by the callers.
/// </summary>
public class ReportService
{
    private readonly AppDbContext _db;
    private readonly StatsService _stats;
    private readonly NutritionService _nutrition;

    public ReportService(AppDbContext db, StatsService stats, NutritionService nutrition)
    {
        _db = db;
        _stats = stats;
        _nutrition = nutrition;
    }

    /// <summary>The Monday a ?week= value asks for: one of the last four weeks, else this week.</summary>
    public static DateOnly WeekFrom(string? week, DateOnly today)
    {
        var current = IntakeRules.Monday(today);
        if (!IntakeRules.TryIso(week ?? string.Empty, out var day)) return current;
        var monday = IntakeRules.Monday(day);
        return monday > current || monday < current.AddDays(-7 * (StatsService.WeeksShown - 1)) ? current : monday;
    }

    /// <summary>Null when the student has no profile yet.</summary>
    public async Task<WeekReport?> BuildAsync(int userId, string? week)
    {
        var profile = await _db.UserProfiles.AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.ActivityLevel)
            .Include(p => p.HealthConditions).ThenInclude(c => c.Condition)
            .Include(p => p.Allergies).ThenInclude(a => a.Allergy)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.UserId == userId);
        if (profile == null) return null;

        var today = IntakeRules.Today();
        var monday = WeekFrom(week, today);
        var sunday = monday.AddDays(6);
        var data = await _stats.LoadAsync(userId);
        var eaten = StatsService.Eaten(data);
        var weights = (await _db.ProgressLogs.AsNoTracking()
                .Where(p => p.UserId == userId && p.WeightKg != null && p.LogDate <= sunday)
                .OrderBy(p => p.LogDate)
                .ToListAsync())
            .Select(p => new WeighIn(p.LogDate, (double)p.WeightKg!.Value)).ToList();
        var swaps = data.Swaps[monday].OrderBy(s => s.CreatedAt).ToList();
        var swapIds = swaps.SelectMany(s => new[] { s.OriginalFoodId, s.SuggestedFoodId }).Distinct().ToList();
        var names = await _db.FoodItems.AsNoTracking().Where(f => swapIds.Contains(f.FoodId))
            .ToDictionaryAsync(f => f.FoodId, f => f.Name);
        var dto = ProfileMapper.ToDto(profile);

        var report = new WeekReport
        {
            StudentId = userId,
            Student = string.IsNullOrWhiteSpace(profile.User.DisplayName) ? profile.User.Email ?? "Student" : profile.User.DisplayName!,
            Monday = monday,
            Made = today,
            Weeks = Enumerable.Range(0, StatsService.WeeksShown)
                .Select(i => IntakeRules.Monday(today).AddDays(-7 * (StatsService.WeeksShown - 1 - i))).ToList(),
            Targets = data.Targets,
            Goal = profile.CalorieGoal,
            TargetKg = profile.TargetKg == null ? null : (double)profile.TargetKg.Value,
            Stats = _stats.Week(data, monday, today),
            WeighIns = weights.Where(w => w.Date >= monday).ToList(),
            Before = weights.LastOrDefault(w => w.Date < monday),
            Swaps = swaps.Select(s => new ReportSwap(Name(names, s.OriginalFoodId), Name(names, s.SuggestedFoodId), (double)s.CostDiff)).ToList(),
            SwapLine = StatsRules.SwapLine(swaps.Count, swaps.Sum(s => (double)s.CostDiff)),
            Referral = _nutrition.ReferralText(new ProfileInput(Age: profile.Age, Sex: dto.Sex, Weight: (double)profile.WeightKg,
                Height: (double)profile.HeightCm, Activity: dto.Activity, Goal: dto.Goal, TargetKg: dto.TargetKg ?? double.NaN,
                Conditions: dto.Conditions)),
        };
        for (var i = 0; i < 7; i++)
        {
            var date = monday.AddDays(i);
            var day = new ReportDay
            {
                Date = date,
                Future = date > today,
                Stats = StatsRules.Day(date, eaten, data.Targets, _nutrition),
                Eaten = StatsService.Meals(data, date).Where(m => m.Confirmed).Select(m => m.Name).ToList(),
            };
            foreach (var log in data.Intake.Where(l => l.LogDate == date && l.PlanSlot == null))
            {
                var name = data.Foods.TryGetValue(log.FoodId, out var food) ? food.Name : "Added food";
                day.Eaten.Add(log.Servings == 1m ? name : name + " x" + log.Servings.ToString("0.##", CultureInfo.InvariantCulture));
            }
            report.Days.Add(day);
        }
        return report;
    }

    private static string Name(Dictionary<int, string> names, int? id) =>
        id != null && names.TryGetValue(id.Value, out var name) ? name : "a removed dish";

    /// <summary>"Dec 22 to 28, 2026", with both months or years when they differ.</summary>
    public static string Span(DateOnly monday)
    {
        var sunday = monday.AddDays(6);
        string F(DateOnly d, string format) => d.ToString(format, CultureInfo.InvariantCulture);
        return F(monday, monday.Year != sunday.Year ? "MMM d, yyyy" : "MMM d") + " to "
            + F(sunday, monday.Month != sunday.Month ? "MMM d, yyyy" : "%d, yyyy");
    }
}
