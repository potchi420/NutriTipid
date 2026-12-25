using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Data.Seed;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// Loads what StatsRules needs from the database. The dashboard, progress page, clinic report and assistant all read
/// their figures through this class, so they cannot disagree. Read only.
/// </summary>
public class StatsService
{
    public const int WeeksShown = 4;
    private static readonly int PlainRiceId = FoodSeed.FoodItems.First(f => f.Name == PlannerDishes.PlainRice).FoodId;
    private static readonly string[] NutrientCodes = { "PROT", "CARB", "FAT", "FE", "VITA", "VITC" };

    private readonly AppDbContext _db;
    private readonly NutritionService _nutrition;

    public StatsService(AppDbContext db, NutritionService nutrition)
    {
        _db = db;
        _nutrition = nutrition;
    }

    /// <summary>One student's rows for the last four weeks.</summary>
    public sealed class Data
    {
        public Targets Targets { get; init; } = new(100, 0, null);
        /// <summary>The estimate for a breakfast from home, null without a profile.</summary>
        public PlannerNutrients? HomeBreakfast { get; init; }
        public DateOnly? FirstPlan { get; init; }
        /// <summary>Monday to the newest plan of that week.</summary>
        public Dictionary<DateOnly, MealPlan> Plans { get; init; } = new();
        public List<IntakeLog> Intake { get; init; } = new();
        /// <summary>Accepted swaps by the Monday of the plan they changed.</summary>
        public ILookup<DateOnly, SwapHistory> Swaps { get; init; } = Array.Empty<SwapHistory>().ToLookup(_ => DateOnly.MinValue);
        /// <summary>Days with a budget of their own. The adherence figures keep using the usual budget.</summary>
        public Dictionary<DateOnly, double> DayBudgets { get; init; } = new();
        public Dictionary<int, FoodItem> Foods { get; init; } = new();
        public Dictionary<int, PlannerDish> Dishes { get; init; } = new();
    }

    // ---------- loading ----------

    public async Task<Data> LoadAsync(int userId)
    {
        return (await LoadAsync(new List<int> { userId }))[userId];
    }

    public async Task<Dictionary<int, Data>> LoadAsync(List<int> ids)
    {
        var thisMonday = IntakeRules.Monday(IntakeRules.Today());
        var first = thisMonday.AddDays(-7 * (WeeksShown - 1));

        var profiles = await _db.UserProfiles.AsNoTracking()
            .Include(p => p.ActivityLevel)
            .Include(p => p.HealthConditions).ThenInclude(c => c.Condition)
            .AsSplitQuery()
            .Where(p => ids.Contains(p.UserId))
            .ToListAsync();
        var firstPlans = await _db.MealPlans.AsNoTracking()
            .Where(p => ids.Contains(p.UserId))
            .GroupBy(p => p.UserId)
            .Select(g => new { UserId = g.Key, At = g.Min(p => p.CreatedAt) })
            .ToListAsync();
        var plans = await _db.MealPlans.AsNoTracking()
            .Include(p => p.Details)
            .Where(p => ids.Contains(p.UserId) && p.StartDate >= first)
            .OrderBy(p => p.PlanId)
            .ToListAsync();
        var intake = await _db.IntakeLogs.AsNoTracking()
            .Where(l => ids.Contains(l.UserId) && l.LogDate >= first)
            .OrderBy(l => l.LogId)
            .ToListAsync();
        // a plan can be made the week before, so go back one more week (midnight in the Philippines, UTC+8)
        var sinceUtc = DateTime.SpecifyKind(first.AddDays(-7).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddHours(-8);
        var swaps = await _db.SwapHistories.AsNoTracking()
            .Include(s => s.Detail).ThenInclude(d => d!.Plan)
            .Where(s => ids.Contains(s.UserId) && s.Accepted && s.CreatedAt >= sinceUtc)
            .ToListAsync();

        var dayBudgets = await _db.DayBudgets.AsNoTracking()
            .Where(b => ids.Contains(b.UserId) && b.BudgetDate >= thisMonday)
            .ToListAsync();

        var foodIds = plans.SelectMany(p => p.Details.Select(d => d.FoodId))
            .Concat(intake.Select(l => l.FoodId))
            .Distinct()
            .ToList();
        var foods = await _db.FoodItems.AsNoTracking()
            .Include(f => f.Category)
            .Include(f => f.Nutrients).ThenInclude(n => n.Nutrient)
            .AsSplitQuery()
            .Where(f => foodIds.Contains(f.FoodId))
            .ToListAsync();
        var byId = foods.ToDictionary(f => f.FoodId);
        var dishes = PlannerDishes.Build(foods.Select(f => new PlannerDishSource(
                f.FoodId, f.Name, f.Category.Name, (double)f.Price, f.IsActive,
                f.Nutrients.ToDictionary(n => n.Nutrient.Code, n => (double)n.AmountPerServing),
                new List<string>())))
            .ToDictionary(d => d.FoodId);

        var result = new Dictionary<int, Data>();
        foreach (var id in ids.Distinct())
        {
            var profile = profiles.FirstOrDefault(p => p.UserId == id);
            var targets = new Targets(PlannerEngine.BudgetFor(profile == null ? null : (double)profile.DailyBudget), 0, null);
            PlannerNutrients? breakfast = null;
            if (profile != null)
            {
                var dto = ProfileMapper.ToDto(profile);
                var refs = _nutrition.Pdri(new ProfileInput(
                    Age: dto.Age ?? double.NaN,
                    Sex: dto.Sex,
                    Weight: dto.Weight ?? double.NaN,
                    Height: dto.Height ?? double.NaN,
                    Activity: dto.Activity,
                    Goal: dto.Goal,
                    TargetKg: dto.TargetKg ?? double.NaN,
                    Conditions: dto.Conditions));
                breakfast = PlannerEngine.HomeBreakfast(refs);
                targets = targets with { Kcal = profile.CalorieTarget, Refs = refs with { Kcal = profile.CalorieTarget } };
            }
            var made = firstPlans.FirstOrDefault(p => p.UserId == id);
            result[id] = new Data
            {
                Targets = targets,
                HomeBreakfast = breakfast,
                FirstPlan = made == null ? null : DateOnly.FromDateTime(made.At.AddHours(8)),
                // a week's newest plan is the one in force (rows are ordered by id)
                Plans = plans.Where(p => p.UserId == id).GroupBy(p => p.StartDate).ToDictionary(g => g.Key, g => g.Last()),
                Intake = intake.Where(l => l.UserId == id).ToList(),
                Swaps = swaps.Where(s => s.UserId == id).ToLookup(WeekOf),
                DayBudgets = dayBudgets.Where(b => b.UserId == id).ToDictionary(b => b.BudgetDate, b => (double)b.Amount),
                Foods = byId,
                Dishes = dishes,
            };
        }
        return result;
    }

    /// <summary>The week of the plan the swap changed. A swap whose meal was replaced since counts by its date.</summary>
    private static DateOnly WeekOf(SwapHistory s)
    {
        return s.Detail?.Plan.StartDate ?? IntakeRules.Monday(DateOnly.FromDateTime(s.CreatedAt.AddHours(8)));
    }

    // ---------- shaping ----------

    /// <summary>The planned meals of one day: the confirmed record where there is one, else the stored plan.</summary>
    public static List<PlanMealDto> Meals(Data data, DateOnly date)
    {
        var monday = IntakeRules.Monday(date);
        var confirmed = data.Intake.Where(l => l.LogDate == date && l.PlanSlot != null)
            .GroupBy(l => l.PlanSlot!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var planned = new List<List<DetailRow>>();
        if (data.Plans.TryGetValue(monday, out var plan))
        {
            planned = StatsRules.Slots(plan.Details.Select(d => new DetailRow(d.DetailId, d.DayNo, d.MealTypeId, d.FoodId,
                (double)d.Servings, (double)d.Cost)), date.DayNumber - monday.DayNumber + 1);
        }

        var meals = new List<PlanMealDto>();
        for (var slot = 0; slot < 5; slot++)
        {
            if (confirmed.TryGetValue(slot, out var logs))
            {
                meals.Add(Meal(data, slot, true, logs.Select(l => new DetailRow(l.LogId, 0, l.MealTypeId, l.FoodId,
                    (double)l.Servings, (double)l.ActualCost)).ToList()));
            }
            else if (slot < planned.Count)
            {
                meals.Add(Meal(data, slot, false, planned[slot]));
            }
        }
        return meals;
    }

    private static PlanMealDto Meal(Data data, int slot, bool confirmed, List<DetailRow> parts)
    {
        var meal = new PlanMealDto { Slot = slot, Confirmed = confirmed, Dot = "B", C = "#5F6F65" };
        var home = parts.Count == 0 || parts.All(p => IsHomeFood(data, p.FoodId));
        if (home)
        {
            meal.FromHome = true;
            meal.Name = slot == 0 ? IntakeRules.HomeBreakfastName : IntakeRules.HomeMealName;
            meal.Kcal = parts.Count == 0
                ? (int)Math.Floor((slot == 0 ? data.HomeBreakfast?.Kcal ?? 0 : 0) + 0.5)
                : (int)Math.Floor(parts.Sum(p => Amount(data, p.FoodId, "KCAL") * p.Servings) + 0.5);
            return meal;
        }

        var main = parts.Count < 2 ? parts[0] : parts.FirstOrDefault(p => p.FoodId != PlainRiceId) ?? parts[0];
        var rice = parts.FirstOrDefault(p => p != main);
        meal.Parts = parts;
        meal.Price = parts.Sum(p => p.Cost);
        meal.Kcal = (int)Math.Floor(parts.Sum(p => Amount(data, p.FoodId, "KCAL") * p.Servings) + 0.5);
        if (data.Foods.TryGetValue(main.FoodId, out var food))
        {
            meal.Name = food.Name;
            if (rice != null)
            {
                var cups = (int)rice.Servings;
                meal.Name += cups > 1 ? " + " + cups.ToString(CultureInfo.InvariantCulture) + " cups rice" : " + rice";
            }
        }
        if (data.Dishes.TryGetValue(main.FoodId, out var dish))
        {
            meal.Dot = dish.Dot;
            meal.C = dish.Color;
            meal.Ink = dish.Ink;
        }
        return meal;
    }

    private static bool IsHomeFood(Data data, int foodId)
    {
        return data.Foods.TryGetValue(foodId, out var f) && f.OwnerUserId != null
            && (f.Notes == IntakeRules.HomeBreakfastNote || f.Notes == IntakeRules.HomeMealNote);
    }

    private static double Amount(Data data, int foodId, string code)
    {
        if (!data.Foods.TryGetValue(foodId, out var food)) return 0;
        var hit = food.Nutrients.FirstOrDefault(n => n.Nutrient.Code == code);
        return hit == null ? 0 : (double)hit.AmountPerServing;
    }

    /// <summary>Everything eaten: confirmed planned meal parts and added servings (both are IntakeLog rows).</summary>
    public static List<EatenItem> Eaten(Data data)
    {
        return data.Intake.Select(l =>
        {
            var s = (double)l.Servings;
            double A(string code) => Amount(data, l.FoodId, code) * s;
            var missing = !data.Foods.TryGetValue(l.FoodId, out var f)
                || NutrientCodes.Any(c => f.Nutrients.All(n => n.Nutrient.Code != c));
            return new EatenItem(l.LogDate, (double)l.ActualCost, A("KCAL"), A("PROT"), A("CARB"), A("FAT"), A("NA"),
                A("FE"), A("VITA"), A("VITC"), missing);
        }).ToList();
    }

    private static List<PlannedMeal> Planned(Data data, DateOnly monday)
    {
        return Enumerable.Range(0, 7).Select(i => monday.AddDays(i))
            .SelectMany(d => Meals(data, d).Select(m => new PlannedMeal(d, m.Slot, m.Confirmed)))
            .ToList();
    }

    public WeekStats Week(Data data, DateOnly monday, DateOnly today)
    {
        return StatsRules.Week(monday, today, Eaten(data), Planned(data, monday), data.FirstPlan, data.Targets, _nutrition);
    }

    public StatsDto Build(Data data)
    {
        var today = IntakeRules.Today();
        var monday = IntakeRules.Monday(today);
        var eaten = Eaten(data);
        var week = Week(data, monday, today);

        var dto = new StatsDto
        {
            Today = IntakeRules.Iso(today),
            WeekStart = IntakeRules.Iso(monday),
            FirstPlanDate = data.FirstPlan == null ? null : IntakeRules.Iso(data.FirstPlan.Value),
            HasProfile = data.Targets.Refs != null,
            HasPlan = data.Plans.ContainsKey(monday),
            Budget = data.Targets.Budget,
            KcalTarget = data.Targets.Kcal,
            ProteinTarget = data.Targets.Refs?.Protein ?? 0,
            Week = week,
            SwapLine = StatsRules.SwapLine(data.Swaps[monday].Count(), data.Swaps[monday].Sum(s => (double)s.CostDiff)),
            MicroNote = StatsRules.MicroNote(week.VitAPct, week.VitCPct, week.IronPct),
            BalanceNote = StatsRules.BalanceNote(week),
        };

        for (var i = 0; i < 7; i++)
        {
            var date = monday.AddDays(i);
            var meals = Meals(data, date);
            var extras = data.Intake.Where(l => l.LogDate == date && l.PlanSlot == null).Sum(l => (double)l.ActualCost);
            dto.Days.Add(new StatsDayDto
            {
                Date = IntakeRules.Iso(date),
                Future = date > today,
                CanConfirm = date <= today && data.FirstPlan != null && date >= data.FirstPlan && meals.Count > 0,
                Eaten = StatsRules.Day(date, eaten, data.Targets, _nutrition),
                Meals = meals,
                Budget = data.DayBudgets.TryGetValue(date, out var own) ? own : data.Targets.Budget,
                PlannedSpend = meals.Sum(m => m.Price) + extras,
            });
        }

        for (var back = WeeksShown - 1; back >= 0; back--)
        {
            var start = monday.AddDays(-7 * back);
            var w = back == 0 ? week : Week(data, start, today);
            dto.Trend.Add(new TrendWeekDto
            {
                Label = back == 0 ? "This week" : ProgressService.FmtDate(start),
                Meal = w.Meals.Pct,
                Budget = w.BudgetPct,
            });
        }
        return dto;
    }

    public async Task<StatsDto> GetAsync(int userId)
    {
        return Build(await LoadAsync(userId));
    }
}
