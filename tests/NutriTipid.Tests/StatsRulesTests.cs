using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Services;
using Xunit;

namespace NutriTipid.Tests;

/// <summary>
/// The figures every page shows, with hand-checked values. Targets: 2000 kcal, 60 g protein, vitamin A 600,
/// vitamin C 75, iron 20, sodium limit 2300, budget P100. 2026-12-14 is a Monday.
/// </summary>
public class StatsRulesTests
{
    private static readonly DateOnly Mon = new(2026, 12, 14);
    private static readonly PdriRefs Refs = new(2000, 60, 600, 75, 20,
        new AmdrRanges(new AmdrRange(10, 15), new AmdrRange(15, 30), new AmdrRange(55, 70)), 2300, false);
    private static readonly Targets Goal = new(100, 2000, Refs);
    private static readonly NutritionService Nutrition = new();

    private static DateOnly Day(int offset) => Mon.AddDays(offset);

    // Monday: FNRI (100+100+50+50+100)/5 = 80. Tuesday: (0+50+25+100+0)/5 = 35, less 10 for sodium = 25.
    private static List<EatenItem> TwoDays() => new()
    {
        new EatenItem(Day(0), 80, 2000, Protein: 60, Iron: 10, VitA: 300, VitC: 75),
        new EatenItem(Day(1), 120, 1000, Protein: 30, Sodium: 2400, Iron: 5, VitA: 600, VitC: 0),
    };

    /// <summary>Four planned meals on each of the seven days, confirmed where the set says so.</summary>
    private static List<PlannedMeal> Plan(params (int Day, int Count)[] confirmed) =>
        Enumerable.Range(0, 7)
            .SelectMany(d => Enumerable.Range(0, 4)
                .Select(slot => new PlannedMeal(Day(d), slot, confirmed.Any(c => c.Day == d && slot < c.Count))))
            .ToList();

    [Fact]
    public void Adherence_starts_at_the_first_plan_date_when_it_is_mid_week()
    {
        // first plan Wednesday, today Friday, nothing confirmed today: Wednesday and Thursday, 4 + 3 of 8
        var a = StatsRules.Meals(Plan((2, 4), (3, 3)), Mon, Day(2), Day(4));
        Assert.Equal(7, a.Confirmed);
        Assert.Equal(8, a.Planned);
        Assert.Equal(88, a.Pct);
    }

    [Fact]
    public void Adherence_counts_today_only_once_something_is_confirmed_today()
    {
        var a = StatsRules.Meals(Plan((2, 4), (3, 3), (4, 1)), Mon, Day(2), Day(4));
        Assert.Equal(8, a.Confirmed);
        Assert.Equal(12, a.Planned);
        Assert.Equal(67, a.Pct);
    }

    [Fact]
    public void Adherence_starts_on_monday_when_the_plan_is_older()
    {
        var a = StatsRules.Meals(Plan((0, 4)), Mon, Day(-20), Day(2));
        Assert.Equal(4, a.Confirmed);
        Assert.Equal(8, a.Planned);
        Assert.Equal(50, a.Pct);
    }

    [Fact]
    public void Adherence_is_empty_on_the_first_day_and_without_a_plan()
    {
        var first = StatsRules.Meals(Plan(), Mon, Day(0), Day(0));
        Assert.Equal(0, first.Planned);
        Assert.Null(first.Pct);
        var none = StatsRules.Meals(Plan((0, 4)), Mon, null, Day(3));
        Assert.Equal(0, none.Planned);
        Assert.Null(none.Pct);
    }

    [Fact]
    public void A_week_with_nothing_eaten_is_no_data_not_zero()
    {
        var w = StatsRules.Week(Mon, Day(4), new List<EatenItem>(), Plan(), Mon, Goal, Nutrition);
        Assert.Equal(0, w.LoggedDays);
        Assert.Equal(0, w.TotalSpent);
        Assert.Null(w.Meals.Pct);
        Assert.Null(w.BudgetPct);
        Assert.Null(w.AvgKcal);
        Assert.Null(w.AvgSpend);
        Assert.Null(w.KcalPct);
        Assert.Null(w.ProteinPct);
        Assert.Null(w.Fnri);
        Assert.Null(w.VitAPct);
        Assert.Null(w.HighestKcalDay);
    }

    [Fact]
    public void Averages_are_over_logged_days_only()
    {
        var w = StatsRules.Week(Mon, Day(4), TwoDays(), Plan(), Mon, Goal, Nutrition);
        Assert.Equal(2, w.LoggedDays);
        Assert.Equal(200, w.TotalSpent);
        Assert.Equal(100, w.AvgSpend);
        Assert.Equal(1500, w.AvgKcal);
        Assert.Equal(75, w.KcalPct);
        Assert.Equal(1, w.OnTarget);
        Assert.Equal(1, w.ProteinHits);
        Assert.Equal(50, w.ProteinPct);
        Assert.Equal(45, w.AvgProtein);
        Assert.Equal("Monday", w.HighestKcalDay);
    }

    [Fact]
    public void Fnri_and_micronutrients_average_the_logged_days()
    {
        var w = StatsRules.Week(Mon, Day(4), TwoDays(), Plan(), Mon, Goal, Nutrition);
        Assert.Equal(53, w.Fnri);      // (80 + 25) / 2 = 52.5
        Assert.Equal(75, w.VitAPct);   // 450 of 600
        Assert.Equal(50, w.VitCPct);   // 37.5 of 75
        Assert.Equal(38, w.IronPct);   // 7.5 of 20 = 37.5
    }

    [Fact]
    public void A_day_over_budget_is_not_within_it()
    {
        var w = StatsRules.Week(Mon, Day(4), TwoDays(), Plan(), Mon, Goal, Nutrition);
        Assert.Equal(1, w.WithinBudget);   // P80 is, P120 is not
        Assert.Equal(50, w.BudgetPct);
        var exact = new List<EatenItem> { new(Day(0), 100, 500) };
        Assert.Equal(100, StatsRules.Week(Mon, Day(0), exact, Plan(), Mon, Goal, Nutrition).BudgetPct);
    }

    [Fact]
    public void Items_after_today_are_left_out()
    {
        var w = StatsRules.Week(Mon, Day(0), TwoDays(), Plan(), Mon, Goal, Nutrition);
        Assert.Equal(1, w.LoggedDays);
        Assert.Equal(80, w.TotalSpent);
        Assert.Null(w.HighestKcalDay);
    }

    [Fact]
    public void Without_a_profile_nothing_is_compared_with_a_target()
    {
        var w = StatsRules.Week(Mon, Day(4), TwoDays(), Plan(), Mon, new Targets(100, 0, null), Nutrition);
        Assert.Equal(1500, w.AvgKcal);
        Assert.Null(w.KcalPct);
        Assert.Null(w.Fnri);
        Assert.Null(w.VitCPct);
    }

    [Theory]
    [InlineData(0, 0, "No swaps accepted this week.")]
    [InlineData(1, -5, "1 swap accepted this week, P5 saved.")]
    [InlineData(2, 10, "2 swaps accepted this week, P10 added to the plan.")]
    [InlineData(2, 0, "2 swaps accepted this week, no change in price.")]
    public void Swap_line_says_saved_or_added_by_the_sign(int count, double net, string expected)
    {
        Assert.Equal(expected, StatsRules.SwapLine(count, net));
    }

    [Theory]
    [InlineData(90, 40, 60, "Vitamin A leads, Vitamin C lags.")]
    [InlineData(40, 90, 30, "Vitamin C leads, iron lags.")]
    [InlineData(100, 140, 120, "All three are at or above your daily PDRI.")]
    [InlineData(50, 50, 50, "All three are at the same share of your daily PDRI.")]
    public void Micro_note_follows_the_shares(int a, int c, int iron, string expected)
    {
        Assert.Equal(expected, StatsRules.MicroNote(a, c, iron));
    }

    [Fact]
    public void Food_without_nutrient_data_is_flagged()
    {
        var items = new List<EatenItem> { new(Day(0), 30, 250, Missing: true) };
        Assert.True(StatsRules.Day(Day(0), items, Goal, Nutrition).Missing);
        Assert.True(StatsRules.Week(Mon, Day(0), items, Plan(), Mon, Goal, Nutrition).Missing);
        Assert.False(StatsRules.Week(Mon, Day(4), TwoDays(), Plan(), Mon, Goal, Nutrition).Missing);
    }

    [Fact]
    public void Two_snacks_are_two_slots_and_a_rice_meal_is_one()
    {
        var rows = new List<DetailRow>
        {
            new(1, 1, 1, 10, 1, 20), new(2, 1, 2, 11, 1, 30), new(3, 1, 2, 99, 1, 15),
            new(4, 1, 4, 12, 1, 10), new(5, 1, 4, 12, 1, 10),
        };
        var slots = StatsRules.Slots(rows, 1);
        Assert.Equal(5, slots.Count);
        Assert.Equal(2, slots[1].Count);
        Assert.Empty(slots[2]);
        Assert.Single(slots[3]);
        Assert.Single(slots[4]);
        Assert.Equal(4, StatsRules.MealTypeFor(4));
    }

    [Theory]
    [InlineData("1.20", "1.2")]
    [InlineData("1.38", "1.375")]
    [InlineData("1.55", "1.55")]
    [InlineData("1.73", "1.725")]
    [InlineData("1.90", "1.9")]
    public void Activity_factor_stored_with_two_decimals_reads_back_exactly(string stored, string expected)
    {
        var value = decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, NutriTipid.Web.Models.ProfileMapper.FactorText(value));
    }

    // ---------- what counts as eaten ----------

    private static FoodItem Food(int id, params (string Code, decimal Amount)[] nutrients)
    {
        var food = new FoodItem { FoodId = id, Name = "Food " + id };
        foreach (var n in nutrients)
        {
            food.Nutrients.Add(new FoodNutrient { FoodId = id, Nutrient = new Nutrient { Code = n.Code }, AmountPerServing = n.Amount });
        }
        return food;
    }

    [Fact]
    public void Only_log_rows_count_as_eaten_and_a_calories_only_food_is_missing_data()
    {
        var full = Food(1, ("KCAL", 100), ("PROT", 5), ("CARB", 10), ("FAT", 2), ("NA", 50), ("FE", 1), ("VITA", 30), ("VITC", 4));
        var own = Food(2, ("KCAL", 200));
        var data = new StatsService.Data
        {
            Foods = new() { [1] = full, [2] = own },
            Intake = new()
            {
                new IntakeLog { LogDate = Day(0), FoodId = 1, Servings = 2, ActualCost = 50, PlanSlot = 0, MealTypeId = 1 },
                new IntakeLog { LogDate = Day(0), FoodId = 2, Servings = 1, ActualCost = 20, MealTypeId = 4 },
            },
        };
        var eaten = StatsService.Eaten(data);
        Assert.Equal(2, eaten.Count);
        Assert.Equal(200, eaten[0].Kcal);
        Assert.Equal(10, eaten[0].Protein);
        Assert.False(eaten[0].Missing);
        Assert.Equal(200, eaten[1].Kcal);
        Assert.True(eaten[1].Missing);
    }

    [Fact]
    public void A_planned_meal_is_not_eaten_until_confirmed_and_the_record_outlives_the_plan()
    {
        var plan = new MealPlan { StartDate = Mon };
        plan.Details.Add(new MealPlanDetail { DetailId = 1, DayNo = 1, MealTypeId = 2, FoodId = 1, Servings = 1, Cost = 40 });
        var data = new StatsService.Data
        {
            Foods = new() { [1] = Food(1, ("KCAL", 100)), [2] = Food(2, ("KCAL", 300)) },
            Plans = new() { [Mon] = plan },
        };
        Assert.Empty(StatsService.Eaten(data));
        var before = StatsService.Meals(data, Day(0));
        Assert.Equal(4, before.Count);
        Assert.False(before[1].Confirmed);
        Assert.Equal(40, before[1].Price);

        // the plan changes later; the confirmed lunch keeps what was recorded
        data.Intake.Add(new IntakeLog { LogDate = Day(0), FoodId = 2, Servings = 1, ActualCost = 55, PlanSlot = 1, MealTypeId = 2 });
        var after = StatsService.Meals(data, Day(0));
        Assert.True(after[1].Confirmed);
        Assert.Equal(55, after[1].Price);
        Assert.Equal(300, after[1].Kcal);
        Assert.Single(StatsService.Eaten(data));
    }
}
