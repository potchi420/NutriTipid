using System.Globalization;

namespace NutriTipid.Web.Services;

/// <summary>One thing the student ate: a confirmed planned meal part or a serving added by hand.</summary>
public record EatenItem(DateOnly Date, double Cost, double Kcal, double Protein = 0, double Carbs = 0, double Fat = 0,
    double Sodium = 0, double Iron = 0, double VitA = 0, double VitC = 0, bool Missing = false);

/// <summary>One planned meal of a day (slot 0 to 4) and whether the student confirmed eating it.</summary>
public record PlannedMeal(DateOnly Date, int Slot, bool Confirmed);

/// <summary>The student's daily targets. Refs null = no profile saved, so nothing is compared.</summary>
public record Targets(double Budget, int Kcal, PdriRefs? Refs);

/// <summary>A meal plan detail row, the fields the slot rules need.</summary>
public record DetailRow(int DetailId, int DayNo, int MealTypeId, int FoodId, double Servings, double Cost);

/// <summary>What one day adds up to. Logged = at least one eaten item.</summary>
public record DayStats(DateOnly Date, bool Logged, double Spent, double Kcal, double Protein, double Carbs, double Fat,
    double Sodium, double Iron, double VitA, double VitC, bool Missing, double? Fnri, int? KcalPct,
    int? VitAPct, int? VitCPct, int? IronPct);

/// <summary>Confirmed planned meals over planned meals. Pct is null when there is nothing to compare.</summary>
public record Adherence(int Confirmed, int Planned, int? Pct);

/// <summary>One week over its logged days. Every percentage and average is null when there is no logged day.</summary>
public record WeekStats(Adherence Meals, int LoggedDays, int WithinBudget, int? BudgetPct, double TotalSpent,
    int? AvgSpend, int? AvgKcal, int? KcalPct, int OnTarget, int ProteinHits, int? ProteinPct, int? AvgProtein,
    int? Fnri, int? VitAPct, int? VitCPct, int? IronPct, bool Missing, string? HighestKcalDay);

/// <summary>
/// Every figure the dashboard, progress page, clinic report and assistant show is computed here, from eaten items
/// only (confirmed planned meals and added servings). Pure: no database, no clock (today is passed in).
/// </summary>
public static class StatsRules
{
    /// <summary>A day is on target when its calories are within this share of the target.</summary>
    public const double TargetBand = 0.10;

    public const string MissingNote =
        "Some logged foods have no full nutrient data, so protein, macros, vitamins and FNRI score may read low.";

    private static int JsRound(double v) => (int)Math.Floor(v + 0.5);

    private static int Pct(double part, double whole) => JsRound(part / whole * 100);

    // ---------- planned meals ----------

    /// <summary>
    /// The detail rows of each slot of one plan day, as PlannerService reads them: breakfast, lunch and dinner take
    /// every row of their meal type, two snacks share meal type 4 and are one row each. Slots 0 to 3 always exist
    /// (an empty one is a meal from home); the second snack only when it has a row.
    /// </summary>
    public static List<List<DetailRow>> Slots(IEnumerable<DetailRow> details, int dayNo)
    {
        var day = details.Where(d => d.DayNo == dayNo).OrderBy(d => d.DetailId).ToList();
        var slots = new List<List<DetailRow>>();
        for (var type = 1; type <= 3; type++)
        {
            slots.Add(day.Where(d => d.MealTypeId == type).ToList());
        }
        var snacks = day.Where(d => d.MealTypeId == 4).ToList();
        slots.Add(snacks.Take(1).ToList());
        if (snacks.Count > 1) slots.Add(snacks.Skip(1).Take(1).ToList());
        return slots;
    }

    /// <summary>MealTypeId of a slot: 1 to 3 for the three meals, 4 for both snacks.</summary>
    public static int MealTypeFor(int slot) => slot >= 3 ? 4 : slot + 1;

    // ---------- one day ----------

    public static DayStats Day(DateOnly date, IEnumerable<EatenItem> items, Targets targets, NutritionService nutrition)
    {
        var mine = items.Where(i => i.Date == date).ToList();
        double spent = mine.Sum(i => i.Cost), kcal = mine.Sum(i => i.Kcal), protein = mine.Sum(i => i.Protein),
            carbs = mine.Sum(i => i.Carbs), fat = mine.Sum(i => i.Fat), sodium = mine.Sum(i => i.Sodium),
            iron = mine.Sum(i => i.Iron), vitA = mine.Sum(i => i.VitA), vitC = mine.Sum(i => i.VitC);
        var logged = mine.Count > 0;
        var r = targets.Refs;
        double? fnri = null;
        int? kcalPct = null, a = null, c = null, fe = null;
        if (logged && r != null)
        {
            fnri = nutrition.FnriScore(new DayIntake(kcal, protein, iron, vitA, vitC, sodium), r);
            if (targets.Kcal > 0) kcalPct = Pct(kcal, targets.Kcal);
            a = Pct(vitA, r.VitA);
            c = Pct(vitC, r.VitC);
            fe = Pct(iron, r.Iron);
        }
        return new DayStats(date, logged, spent, kcal, protein, carbs, fat, sodium, iron, vitA, vitC,
            mine.Any(i => i.Missing), fnri, kcalPct, a, c, fe);
    }

    // ---------- meal adherence ----------

    /// <summary>
    /// Confirmed planned meals over planned meals of one week: from the later of Monday and the first plan date
    /// through yesterday, plus today once something is confirmed today.
    /// </summary>
    public static Adherence Meals(IEnumerable<PlannedMeal> planned, DateOnly monday, DateOnly? firstPlan, DateOnly today)
    {
        if (firstPlan == null) return new Adherence(0, 0, null);
        var start = firstPlan.Value > monday ? firstPlan.Value : monday;
        var sunday = monday.AddDays(6);
        var all = planned.Where(p => p.Date >= start && p.Date <= sunday && p.Date <= today).ToList();
        if (!all.Any(p => p.Date == today && p.Confirmed)) all.RemoveAll(p => p.Date == today);
        var done = all.Count(p => p.Confirmed);
        return new Adherence(done, all.Count, all.Count == 0 ? null : Pct(done, all.Count));
    }

    // ---------- one week ----------

    /// <summary>The week of the given Monday, over its logged days up to today.</summary>
    public static WeekStats Week(DateOnly monday, DateOnly today, IReadOnlyList<EatenItem> items,
        IEnumerable<PlannedMeal> planned, DateOnly? firstPlan, Targets targets, NutritionService nutrition)
    {
        var days = Enumerable.Range(0, 7)
            .Select(i => monday.AddDays(i))
            .Where(d => d <= today)
            .Select(d => Day(d, items, targets, nutrition))
            .Where(d => d.Logged)
            .ToList();
        var n = days.Count;
        var meals = Meals(planned, monday, firstPlan, today);
        // a week with nothing eaten is "no data", not 0%
        if (n == 0) meals = meals with { Pct = null };

        var r = targets.Refs;
        var within = days.Count(d => d.Spent <= targets.Budget);
        var spent = days.Sum(d => d.Spent);
        var onTarget = r == null || targets.Kcal <= 0 ? 0
            : days.Count(d => Math.Abs(d.Kcal - targets.Kcal) <= targets.Kcal * TargetBand + 1e-9);
        var hits = r == null ? 0 : days.Count(d => d.Protein >= r.Protein);
        var full = n > 0 && r != null;
        var highest = n < 2 ? null : days.OrderByDescending(d => d.Kcal).ThenBy(d => d.Date).First();
        if (highest != null && days.Count(d => d.Kcal == highest.Kcal) > 1) highest = null;

        return new WeekStats(
            meals,
            n,
            within,
            full ? Pct(within, n) : null,
            spent,
            n == 0 ? null : JsRound(spent / n),
            n == 0 ? null : JsRound(days.Sum(d => d.Kcal) / n),
            full && targets.Kcal > 0 ? Pct(days.Sum(d => d.Kcal) / n, targets.Kcal) : null,
            onTarget,
            hits,
            full ? Pct(hits, n) : null,
            n == 0 ? null : JsRound(days.Sum(d => d.Protein) / n),
            full ? JsRound(days.Sum(d => d.Fnri ?? 0) / n) : null,
            full ? Pct(days.Sum(d => d.VitA) / n, r!.VitA) : null,
            full ? Pct(days.Sum(d => d.VitC) / n, r!.VitC) : null,
            full ? Pct(days.Sum(d => d.Iron) / n, r!.Iron) : null,
            days.Any(d => d.Missing),
            highest?.Date.DayOfWeek.ToString());
    }

    // ---------- sentences ----------

    /// <summary>Accepted swaps of the week and their net peso difference (new price minus old).</summary>
    public static string SwapLine(int count, double net)
    {
        if (count == 0) return "No swaps accepted this week.";
        var head = count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " swap" : " swaps") + " accepted this week, ";
        var pesos = "P" + Math.Abs(net).ToString("0.##", CultureInfo.InvariantCulture);
        if (net < 0) return head + pesos + " saved.";
        if (net > 0) return head + pesos + " added to the plan.";
        return head + "no change in price.";
    }

    /// <summary>Which of the three micros leads and which lags, from the week's shares.</summary>
    public static string MicroNote(int? vitA, int? vitC, int? iron)
    {
        if (vitA == null || vitC == null || iron == null) return "Confirm a meal or add food to see your micronutrients.";
        var list = new[] { (Name: "Vitamin A", Pct: vitA.Value), (Name: "Vitamin C", Pct: vitC.Value), (Name: "Iron", Pct: iron.Value) };
        if (list.All(x => x.Pct >= 100)) return "All three are at or above your daily PDRI.";
        var max = list.Max(x => x.Pct);
        var min = list.Min(x => x.Pct);
        if (max == min) return "All three are at the same share of your daily PDRI.";
        var top = list.Where(x => x.Pct == max).Select(x => x.Name).ToList();
        var low = list.Where(x => x.Pct == min).Select(x => x.Name).ToList();
        string Join(List<string> names) => string.Join(" and ", names);
        return Join(top) + (top.Count > 1 ? " lead, " : " leads, ") + Join(low).Replace("Iron", "iron")
            + (low.Count > 1 ? " lag." : " lags.");
    }

    /// <summary>The calorie balance card's sentence.</summary>
    public static string BalanceNote(WeekStats week)
    {
        if (week.LoggedDays == 0 || week.KcalPct == null) return "No days logged yet this week.";
        var text = week.KcalPct > 110 ? "Your average is above your target."
            : week.KcalPct < 90 ? "Your average is below your target."
            : "Your average is within 10% of your target.";
        if (week.LoggedDays == 1) return text + " Based on one logged day.";
        return week.HighestKcalDay == null ? text : text + " " + week.HighestKcalDay + " was your highest day.";
    }
}
