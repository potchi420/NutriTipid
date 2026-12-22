using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Data.Seed;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// Read-only clinic view. Only students whose profile has ClinicAccess = true are ever listed or reported, and every
/// report view is written to AccessLog.
///
/// A week's numbers are what the student's dashboard shows: the saved plan (with the estimated breakfast from home
/// where no breakfast is bought) plus the logged servings, counted for days up to today.
/// </summary>
public class ClinicService
{
    private const int WeeksShown = 4;
    private const int WeighInsShown = 6;
    private const int LogRows = 30;
    private static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    private static readonly int PlainRiceId = FoodSeed.FoodItems.First(f => f.Name == PlannerDishes.PlainRice).FoodId;

    private readonly AppDbContext _db;
    private readonly NutritionService _nutrition;

    public ClinicService(AppDbContext db, NutritionService nutrition)
    {
        _db = db;
        _nutrition = nutrition;
    }

    private sealed record Loaded(
        Dictionary<int, List<ProgressLog>> Weights,
        Dictionary<int, List<MealPlan>> Plans,
        Dictionary<int, List<IntakeLog>> Intake,
        Dictionary<int, FoodItem> Foods);

    /// <summary>Active, not removed, Student role.</summary>
    private IQueryable<AppUser> Students()
    {
        return _db.Users.AsNoTracking().Where(u => u.IsActive && u.RemovedAt == null
            && _db.UserRoles.Any(ur => ur.UserId == u.Id
                && _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.Student)));
    }

    /// <summary>The profiles the clinic may see: a student who switched sharing on.</summary>
    private IQueryable<UserProfile> Consented()
    {
        return _db.UserProfiles.AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.ActivityLevel)
            .Where(p => p.ClinicAccess && Students().Any(u => u.Id == p.UserId));
    }

    public async Task<ClinicListDto> ListAsync(string? query)
    {
        var profiles = await Consented().ToListAsync();
        var dto = new ClinicListDto
        {
            Sharing = profiles.Count,
            TotalStudents = await Students().CountAsync(),
        };

        var q = (query ?? string.Empty).Trim();
        if (q.Length > 0)
        {
            profiles = profiles.Where(p =>
                NameOf(p.User).Contains(q, StringComparison.OrdinalIgnoreCase)
                || (p.User.Email ?? string.Empty).Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var data = await LoadAsync(profiles.Select(p => p.UserId).ToList());
        foreach (var p in profiles.OrderBy(p => NameOf(p.User), StringComparer.OrdinalIgnoreCase))
        {
            var latestKg = data.Weights.TryGetValue(p.UserId, out var w) && w.Count > 0 ? (double?)w[w.Count - 1].WeightKg : null;
            var bmi = ClinicRules.Bmi(latestKg ?? (double)p.WeightKg, (double)p.HeightCm);
            var weeks = Weeks(p, data);
            dto.Patients.Add(new ClinicPatientRow
            {
                Id = p.UserId,
                Name = NameOf(p.User),
                Email = p.User.Email ?? string.Empty,
                Initials = ClinicRules.Initials(NameOf(p.User)),
                Color = ClinicRules.Color(p.UserId),
                Budget = (double)p.DailyBudget,
                Bmi = bmi,
                BmiCat = bmi == null ? null : ClinicRules.BmiCategory(bmi.Value),
                LatestKg = latestKg,
                Summary = weeks.LastOrDefault(x => x.Summary != null)?.Summary,
            });
        }
        return dto;
    }

    /// <summary>
    /// One student's report, or a refusal message. A report is only returned after its AccessLog row is saved.
    /// </summary>
    public async Task<(ClinicReportDto? Report, string? Refused, bool NotFound)> ReportAsync(int studentId, AppUser viewer)
    {
        if (!await Students().AnyAsync(u => u.Id == studentId))
        {
            return (null, ClinicRules.NoRecordMessage, true);
        }
        var profile = await Consented().FirstOrDefaultAsync(p => p.UserId == studentId);
        if (profile == null)
        {
            return (null, ClinicRules.BlockedMessage, false);
        }

        var data = await LoadAsync(new List<int> { studentId });
        var weights = data.Weights.TryGetValue(studentId, out var all)
            ? all.Skip(Math.Max(0, all.Count - WeighInsShown)).ToList()
            : new List<ProgressLog>();
        var latestKg = weights.Count > 0 ? (double)weights[weights.Count - 1].WeightKg!.Value : (double)profile.WeightKg;
        var bmi = ClinicRules.Bmi(latestKg, (double)profile.HeightCm);
        var name = NameOf(profile.User);

        var at = DateTime.UtcNow;
        _db.AccessLogs.Add(new AccessLog
        {
            ViewerId = viewer.Id,
            ViewedUserId = studentId,
            Action = ClinicRules.ViewAction,
            AccessedAt = at,
        });
        await _db.SaveChangesAsync();

        var report = new ClinicReportDto
        {
            Id = studentId,
            Name = name,
            Email = profile.User.Email ?? string.Empty,
            Initials = ClinicRules.Initials(name),
            Color = ClinicRules.Color(studentId),
            Budget = (double)profile.DailyBudget,
            KcalTarget = profile.CalorieTarget,
            ProteinGoal = ClinicRules.ProteinGoal,
            Bmi = bmi,
            BmiCat = bmi == null ? null : ClinicRules.BmiCategory(bmi.Value),
            Weight = weights.Select(w => new ClinicWeight
            {
                Label = ProgressService.FmtDate(w.LogDate),
                Kg = (double)w.WeightKg!.Value,
            }).ToList(),
            WeightDelta = weights.Count >= 2
                ? ProgressService.Round1((double)(weights[weights.Count - 1].WeightKg!.Value - weights[0].WeightKg!.Value))
                : 0,
            Weeks = Weeks(profile, data),
            LoggedAt = at,
            Viewer = NameOf(viewer),
        };
        return (report, null, false);
    }

    /// <summary>Newest first, only entries about students who still share.</summary>
    public async Task<List<ClinicLogRow>> RecentLogAsync()
    {
        var shared = Consented().Select(p => p.UserId);
        return await _db.AccessLogs.AsNoTracking()
            .Where(a => shared.Contains(a.ViewedUserId))
            .OrderByDescending(a => a.AccessedAt)
            .ThenByDescending(a => a.AccessId)
            .Take(LogRows)
            .Select(a => new ClinicLogRow
            {
                Patient = a.ViewedUser.DisplayName ?? a.ViewedUser.Email ?? string.Empty,
                Action = a.Action,
                At = a.AccessedAt,
            })
            .ToListAsync();
    }

    // ---------- loading ----------

    /// <summary>Weigh-ins, plans and servings of the given (consented) students.</summary>
    private async Task<Loaded> LoadAsync(List<int> ids)
    {
        var first = IntakeRules.Monday(IntakeRules.Today()).AddDays(-7 * (WeeksShown - 1));

        var weights = await _db.ProgressLogs.AsNoTracking()
            .Where(p => ids.Contains(p.UserId) && p.WeightKg != null)
            .OrderBy(p => p.LogDate)
            .ToListAsync();
        var plans = await _db.MealPlans.AsNoTracking()
            .Include(p => p.Details)
            .Where(p => ids.Contains(p.UserId) && p.StartDate >= first)
            .OrderBy(p => p.PlanId)
            .ToListAsync();
        var intake = await _db.IntakeLogs.AsNoTracking()
            .Where(l => ids.Contains(l.UserId) && l.LogDate >= first)
            .ToListAsync();

        var foodIds = plans.SelectMany(p => p.Details.Select(d => d.FoodId))
            .Concat(intake.Select(l => l.FoodId))
            .Distinct()
            .ToList();
        var foods = await _db.FoodItems.AsNoTracking()
            .Include(f => f.Nutrients).ThenInclude(n => n.Nutrient)
            .Where(f => foodIds.Contains(f.FoodId))
            .ToListAsync();

        return new Loaded(
            weights.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToList()),
            plans.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToList()),
            intake.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToList()),
            foods.ToDictionary(f => f.FoodId));
    }

    private List<ClinicWeek> Weeks(UserProfile profile, Loaded data)
    {
        var today = IntakeRules.Today();
        var thisMonday = IntakeRules.Monday(today);
        var plans = data.Plans.TryGetValue(profile.UserId, out var p) ? p : new List<MealPlan>();
        var intake = data.Intake.TryGetValue(profile.UserId, out var i) ? i : new List<IntakeLog>();
        var refs = _nutrition.Pdri(new ProfileInput(
            Age: profile.Age,
            Sex: ProfileMapper.SexCodeFromDb(profile.Sex),
            Weight: (double)profile.WeightKg,
            Height: (double)profile.HeightCm,
            Activity: ProfileMapper.FactorText(profile.ActivityLevel.Factor),
            Goal: ProfileMapper.GoalFromDb(profile.CalorieGoal)));
        var homeKcal = Math.Floor(refs.Kcal * PlannerEngine.BfastShare + 0.5);
        var homeProtein = Math.Floor(refs.Protein * PlannerEngine.BfastShare * 10 + 0.5) / 10;

        var weeks = new List<ClinicWeek>();
        for (var back = WeeksShown - 1; back >= 0; back--)
        {
            var monday = thisMonday.AddDays(-7 * back);
            var sunday = monday.AddDays(6);
            var plan = plans.LastOrDefault(x => x.StartDate == monday);
            var logged = intake.Where(l => l.LogDate >= monday && l.LogDate <= sunday).ToList();
            if (plan == null && logged.Count == 0) continue;

            var week = new ClinicWeek { Label = ClinicRules.WeekLabel(monday) };
            var counted = new List<ClinicDay>();
            for (var day = 0; day < 7; day++)
            {
                var date = monday.AddDays(day);
                var details = plan == null
                    ? new List<MealPlanDetail>()
                    : plan.Details.Where(d => d.DayNo == day + 1).OrderBy(d => d.MealTypeId).ThenBy(d => d.DetailId).ToList();
                if (plan != null)
                {
                    week.Plan.Add(new ClinicPlanDay
                    {
                        Day = DayNames[day],
                        Dishes = details
                            .Where(d => d.FoodId != PlainRiceId && data.Foods.ContainsKey(d.FoodId))
                            .Select(d => data.Foods[d.FoodId].Name)
                            .ToList(),
                        Total = (double)details.Sum(d => d.Cost),
                    });
                }

                var eaten = logged.Where(l => l.LogDate == date).ToList();
                if (date > today || (plan == null && eaten.Count == 0)) continue;
                double kcal = 0, spent = 0, protein = 0;
                foreach (var d in details)
                {
                    spent += (double)d.Cost;
                    kcal += Amount(data, d.FoodId, "KCAL") * (double)d.Servings;
                    protein += Amount(data, d.FoodId, "PROT") * (double)d.Servings;
                }
                if (plan != null && !details.Any(d => d.MealTypeId == 1))
                {
                    kcal += homeKcal;
                    protein += homeProtein;
                }
                foreach (var l in eaten)
                {
                    spent += (double)l.ActualCost;
                    kcal += Amount(data, l.FoodId, "KCAL") * (double)l.Servings;
                    protein += Amount(data, l.FoodId, "PROT") * (double)l.Servings;
                }
                counted.Add(new ClinicDay(kcal, spent, protein));
            }
            week.Summary = ClinicRules.Summarize(counted, (double)profile.DailyBudget, profile.CalorieTarget, ClinicRules.ProteinGoal);
            weeks.Add(week);
        }
        return weeks;
    }

    private static double Amount(Loaded data, int foodId, string code)
    {
        if (!data.Foods.TryGetValue(foodId, out var food)) return 0;
        var hit = food.Nutrients.FirstOrDefault(n => n.Nutrient.Code == code);
        return hit == null ? 0 : (double)hit.AmountPerServing;
    }

    private static string NameOf(AppUser user)
    {
        if (!string.IsNullOrWhiteSpace(user.DisplayName)) return user.DisplayName!;
        return user.Email ?? user.UserName ?? "Student";
    }
}
