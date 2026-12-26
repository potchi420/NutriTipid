using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;

namespace NutriTipid.Web.Services;

/// <summary>
/// The study's data as two CSV files, for students who ticked the study box only. No name, email or account id: a random
/// code stands for the student, kept on the profile so a later export uses the same one. Age is a range and the BMI a
/// class, and the health condition itself is left out, because in a small pilot exact values can point to a person.
/// The figures come from StatsService, the same ones the student sees.
/// </summary>
public class StudyExportService
{
    /// <summary>No 0, 1, I, O, so a code can be read aloud.</summary>
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly AppDbContext _db;
    private readonly StatsService _stats;
    private readonly NutritionService _nutrition;

    public StudyExportService(AppDbContext db, StatsService stats, NutritionService nutrition)
    {
        _db = db;
        _stats = stats;
        _nutrition = nutrition;
    }

    /// <summary>One row per student.</summary>
    public async Task<string> ParticipantsAsync()
    {
        var csv = new StringBuilder("code,sex,age_group,bmi_class,goal,health_rule,daily_budget,calorie_target\n");
        foreach (var p in await StudentsAsync())
        {
            Row(csv, p.StudyCode, p.Sex, AgeGroup(p.Age), BmiClass((double)p.WeightKg, (double)p.HeightCm), p.CalorieGoal,
                Rule(p.HealthConditions.Select(c => c.Condition.SolverAction)), p.DailyBudget, p.CalorieTarget);
        }
        return csv.ToString();
    }

    /// <summary>One row per student and day since the first plan, at most the last four weeks, up to today.</summary>
    public async Task<string> DaysAsync()
    {
        var csv = new StringBuilder("code,date,day_budget,planned_cost,plan_within_budget,meals_planned,meals_eaten,logged,spent," +
            "spent_within_budget,calorie_target,kcal,protein_g,carbs_g,fat_g,sodium_mg,iron_mg,vitamin_a_ug,vitamin_c_mg,fnri_score,values_missing\n");
        var students = await StudentsAsync();
        var all = await _stats.LoadAsync(students.Select(p => p.UserId).ToList());
        var today = IntakeRules.Today();
        foreach (var p in students)
        {
            var data = all[p.UserId];
            if (data.FirstPlan == null) continue;
            var eaten = StatsService.Eaten(data);
            var first = IntakeRules.Monday(today).AddDays(-7 * (StatsService.WeeksShown - 1));
            if (data.FirstPlan.Value > first) first = data.FirstPlan.Value;
            for (var date = first; date <= today; date = date.AddDays(1))
            {
                var day = StatsRules.Day(date, eaten, data.Targets, _nutrition);
                var meals = StatsService.Meals(data, date);
                var budget = data.DayBudgets.TryGetValue(date, out var own) ? own : data.Targets.Budget;
                var planned = meals.Sum(m => m.Price);
                var none = !day.Logged;
                Row(csv, p.StudyCode, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), budget,
                    meals.Count == 0 ? null : planned, meals.Count == 0 ? null : planned <= budget,
                    meals.Count, meals.Count(m => m.Confirmed), day.Logged, none ? null : day.Spent, none ? null : day.Spent <= budget,
                    data.Targets.Kcal, none ? null : day.Kcal, none ? null : day.Protein, none ? null : day.Carbs, none ? null : day.Fat,
                    none ? null : day.Sodium, none ? null : day.Iron, none ? null : day.VitA, none ? null : day.VitC, day.Fnri,
                    none ? null : day.Missing);
            }
        }
        return csv.ToString();
    }

    public Task<int> CountAsync() => Consented().CountAsync();

    private IQueryable<UserProfile> Consented() => _db.UserProfiles.Where(p => p.StudyConsent && p.User.RemovedAt == null);

    /// <summary>In the order of their codes, so the row order says nothing about who joined first.</summary>
    private async Task<List<UserProfile>> StudentsAsync()
    {
        var students = await Consented().Include(p => p.HealthConditions).ThenInclude(c => c.Condition).ToListAsync();
        var taken = (await _db.UserProfiles.Where(p => p.StudyCode != null).Select(p => p.StudyCode!).ToListAsync()).ToHashSet();
        foreach (var p in students.Where(p => p.StudyCode == null))
        {
            do p.StudyCode = NewCode(); while (!taken.Add(p.StudyCode));
        }
        await _db.SaveChangesAsync();
        return students.OrderBy(p => p.StudyCode, StringComparer.Ordinal).ToList();
    }

    private static string NewCode() => "S-" + new string(Enumerable.Range(0, 5).Select(_ => Letters[RandomNumberGenerator.GetInt32(Letters.Length)]).ToArray());

    public static string AgeGroup(int age) => age < 21 ? "18-20" : age < 26 ? "21-25" : age < 36 ? "26-35" : "36 and over";

    public static string BmiClass(double kg, double cm)
    {
        var bmi = kg / Math.Pow(cm / 100, 2);
        return bmi < 18.5 ? "underweight" : bmi < 25 ? "normal" : bmi < 30 ? "overweight" : "obese";
    }

    /// <summary>What the planner does because of the conditions, not which condition it is.</summary>
    public static string Rule(IEnumerable<string> actions)
    {
        var all = actions.ToHashSet();
        var parts = new List<string>();
        if (all.Contains("BLOCK_GOAL_CHANGE") || all.Contains("MAINTAIN_IRON_BOOST")) parts.Add("maintenance");
        if (all.Contains("SODIUM_CAP_TIGHTEN")) parts.Add("lower sodium");
        return parts.Count == 0 ? "none" : string.Join(" and ", parts);
    }

    private static void Row(StringBuilder csv, params object?[] values)
    {
        csv.AppendJoin(',', values.Select(v => v switch
        {
            null => string.Empty,
            bool b => b ? "1" : "0",
            double d => Math.Round(d, 1).ToString(CultureInfo.InvariantCulture),
            decimal d => d.ToString("0.##", CultureInfo.InvariantCulture),
            _ => Convert.ToString(v, CultureInfo.InvariantCulture),
        }));
        csv.Append('\n');
    }
}
