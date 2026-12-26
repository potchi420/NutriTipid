using NutriTipid.Web.Data.Seed;
using NutriTipid.Web.Services;
using Xunit;

namespace NutriTipid.Tests;

/// <summary>
/// The rules added on top of the prototype: the health rule, the goal after a weigh-in, hidden and recent dishes, and
/// rebuilding a week around meals that stay. All on the seeded board.
/// </summary>
public class CorePlanningTests
{
    private static readonly NutritionService N = new();

    // 21, female, 164 cm, light activity: 55 kg is a normal weight, 80 kg is obese, 48 kg is underweight (BMI 17.8)
    private static ProfileInput Student(double kg, double target, string goal, params string[] conditions) =>
        new(Age: 21, Sex: "F", Weight: kg, Height: 164, Activity: "1.375", Goal: goal, TargetKg: target, Conditions: conditions);

    private static List<PlannerDish> Dishes() => PlannerDishes.Build(FoodSeed.FoodItems.Select(f => new PlannerDishSource(
        f.FoodId, f.Name, LookupSeed.FoodCategories.First(c => c.CategoryId == f.CategoryId).Name, (double)f.Price, true,
        FoodSeed.FoodNutrients.Where(n => n.FoodId == f.FoodId).ToDictionary(
            n => LookupSeed.Nutrients.First(x => x.NutrientId == n.NutrientId).Code, n => (double)n.AmountPerServing),
        FoodSeed.FoodAllergens.Where(a => a.FoodId == f.FoodId)
            .Select(a => LookupSeed.Allergies.First(x => x.AllergyId == a.AllergyId).Name).ToList(), f.SoldAt)));

    private static PlannerEngine Engine(double budget = 150, PlannerOptions? options = null, ProfileInput? profile = null) =>
        new(N, Dishes(), budget, N.Pdri(profile ?? Student(55, 55, "hold")), null, LookupSeed.Allergies.Select(a => a.Name), false, options);

    private static List<int> FoodIds(IEnumerable<List<PlannerRow>> week) =>
        week.SelectMany(d => d).Where(r => !r.Packed).Select(r => r.Meal.Main!.FoodId).ToList();

    private static PlannerMeal?[][] Free() => Enumerable.Range(0, 7).Select(_ => new PlannerMeal?[5]).ToArray();

    // ---------- health rule ----------

    [Theory]
    [InlineData(80, 66, "lose", "Diabetes", "hold")]
    [InlineData(48, 52, "gain", "Diabetes", "hold")]
    [InlineData(80, 66, "lose", "Kidney disease", "hold")]
    [InlineData(48, 52, "gain", "Heart disease", "hold")]
    [InlineData(80, 66, "lose", "Fatty liver", "hold")]
    [InlineData(80, 66, "lose", "Another serious illness", "hold")]
    [InlineData(80, 66, "lose", "Anemia", "hold")]
    [InlineData(55, 58, "gain", "Anemia", "hold")]
    [InlineData(48, 52, "gain", "Anemia", "gain")]
    [InlineData(48, 48, "lose", "None", "gain")]
    [InlineData(80, 66, "lose", "Hypertension", "lose")]
    [InlineData(80, 66, "lose", "None", "lose")]
    public void Conditions_decide_which_goal_the_calories_follow(double kg, double target, string goal, string condition, string expected)
    {
        var p = Student(kg, target, goal, condition);
        Assert.Equal(expected, N.HealthGoal(p, goal));
        var deficit = N.KcalParts(p).Deficit;
        Assert.InRange(deficit, expected == "lose" ? 275 : expected == "gain" ? -325 : -25, expected == "lose" ? 325 : expected == "gain" ? -275 : 25);
    }

    [Fact]
    public void Diabetes_removes_the_300_kcal_cut()
    {
        Assert.Equal(300, N.KcalTarget(Student(80, 66, "lose", "Diabetes")) - N.KcalTarget(Student(80, 66, "lose")));
    }

    [Fact]
    public void Only_a_held_goal_names_its_condition()
    {
        Assert.Equal("Diabetes", N.HealthHold(Student(80, 66, "lose", "Diabetes", "Anemia")));
        Assert.Equal("Anemia", N.HealthHold(Student(80, 66, "lose", "Anemia")));
        Assert.Equal("", N.HealthHold(Student(48, 52, "gain", "Anemia")));
        Assert.Equal("", N.HealthHold(Student(80, 66, "lose", "Hypertension")));
        Assert.Equal("", N.HealthHold(null));
    }

    // ---------- after a weigh-in ----------

    [Theory]
    [InlineData(60.1, 60, "lose", "lose")]
    [InlineData(60, 60, "lose", "hold")]
    [InlineData(59.2, 60, "lose", "hold")]
    [InlineData(59.9, 60, "gain", "gain")]
    [InlineData(60, 60, "gain", "hold")]
    [InlineData(62, 60, "hold", "hold")]
    [InlineData(62.1, 60, "hold", "lose")]
    [InlineData(57.9, 60, "hold", "gain")]
    public void Reaching_the_target_ends_the_cut_or_the_gain(double kg, double target, string goal, string expected)
    {
        Assert.Equal(expected, N.NextGoal(Student(kg, target, goal)));
    }

    [Fact]
    public void A_condition_still_holds_after_a_weigh_in()
    {
        Assert.Equal("hold", N.NextGoal(Student(70, 60, "hold", "Diabetes")));
    }

    // ---------- hidden and recent dishes ----------

    [Fact]
    public void Hidden_dishes_are_never_planned_suggested_or_boosted()
    {
        var first = FoodIds(Engine().BuildWeek()).Distinct().Take(5).ToList();
        var engine = Engine(options: new PlannerOptions { Hidden = first });
        var week = engine.BuildWeek();
        Assert.Empty(FoodIds(week).Intersect(first));
        for (var slot = 1; slot < 4; slot++)
        {
            Assert.Empty(engine.SwapCandidates(week, 0, slot, true).Select(c => c.Meal.Main!.FoodId).Intersect(first));
        }
        Assert.Empty(engine.Summarize(week, PlannerEngine.AllPacked()).Boost!.Items.Select(m => m.Main!.FoodId).Intersect(first));
    }

    [Fact]
    public void Plain_rice_cannot_be_hidden()
    {
        var rice = FoodSeed.FoodItems.First(f => f.Name == PlannerDishes.PlainRice).FoodId;
        var plain = FoodIds(Engine().BuildWeek());
        Assert.Equal(plain, FoodIds(Engine(options: new PlannerOptions { Hidden = new[] { rice } }).BuildWeek()));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(150)]
    [InlineData(250)]
    public void Last_weeks_dishes_make_room_for_others(double budget)
    {
        var before = Engine(budget).BuildWeek();
        var last = FoodIds(before);
        var recent = last.Distinct().ToDictionary(id => id, _ => 0.5);
        var engine = Engine(budget, new PlannerOptions { Recent = recent });
        var next = engine.BuildWeek();
        // P100 has few affordable dishes, so there it is mostly the days that change
        var repeats = FoodIds(next).Count(id => recent.ContainsKey(id));
        if (budget >= 150) Assert.True(repeats <= last.Count * 0.6, repeats + " of " + last.Count + " meals repeat");
        var sameSlot = Enumerable.Range(0, 7).Sum(d => Enumerable.Range(1, 3).Count(s => before[d][s].Meal.Name == next[d][s].Meal.Name));
        Assert.True(sameSlot <= 7, sameSlot + " of 21 slots have the same meal");
        Assert.All(next, day => Assert.True(PlannerEngine.Totals(day).Price <= budget));
        // the budget sentence is about the board, not about last week
        Assert.Equal(Engine(budget).BudgetNeeded(), engine.BudgetNeeded());
    }

    [Fact]
    public void Anemia_brings_more_iron_into_the_week()
    {
        double Iron(string condition)
        {
            var refs = N.Pdri(Student(55, 55, "hold", condition));
            return new PlannerEngine(N, Dishes(), 250, refs, null, null, false).BuildWeek()
                .Sum(d => PlannerEngine.Totals(d).N.Iron);
        }
        Assert.True(Iron("Anemia") > Iron("None"));
    }

    // ---------- less money today, sold out today, unknown sodium ----------

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(65)]
    public void A_day_with_its_own_budget_stays_inside_it_and_the_others_do_not_change(double pesos)
    {
        var week = Engine().BuildWeek();
        var engine = Engine(options: new PlannerOptions { DayBudgets = new Dictionary<int, double> { [3] = pesos } });
        var day = engine.RebuildDay(week, 3, true, new PlannerMeal?[5]);
        Assert.InRange(PlannerEngine.Totals(day).Price, 0, pesos);
        Assert.InRange(day.Count, 4, 5);
        // P20 still buys something
        Assert.Equal(pesos == 0, day.All(r => r.Packed));
        Assert.Equal(FoodIds(week.Take(3)), FoodIds(engine.Rebuild(Free(), PlannerEngine.AllPacked()).Take(3)));
    }

    [Fact]
    public void The_day_budget_counts_the_meals_that_stay()
    {
        var week = Engine().BuildWeek();
        var lunch = week[2][1].Meal;
        var engine = Engine(options: new PlannerOptions { DayBudgets = new Dictionary<int, double> { [2] = lunch.Price + 45 } });
        var stay = new PlannerMeal?[5];
        stay[1] = lunch;
        var day = engine.RebuildDay(week, 2, true, stay);
        Assert.Same(lunch, day[1].Meal);
        Assert.InRange(PlannerEngine.Totals(day).Price - lunch.Price, 1, 45);
    }

    [Fact]
    public void No_second_snack_is_added_when_the_snacks_are_not_part_of_the_refit()
    {
        var week = Engine(100).BuildWeek();
        var snack = week[4][3].Meal;
        var stay = new PlannerMeal?[5];
        stay[3] = snack;
        Assert.Equal(4, Engine(300).RebuildDay(week, 4, true, stay, true).Count);
    }

    [Fact]
    public void A_sold_out_dish_is_replaced_that_day_only()
    {
        var week = Engine().BuildWeek();
        var gone = week[1][1].Meal.Main!.FoodId;
        var engine = Engine(options: new PlannerOptions { Unavailable = new Dictionary<int, HashSet<int>> { [1] = new() { gone } } });
        var stay = new PlannerMeal?[] { week[1][0].Meal, null, week[1][2].Meal, week[1][3].Meal, null };
        var day = engine.RebuildDay(week, 1, true, stay, true);
        Assert.NotEqual(gone, day[1].Meal.Main?.FoodId);
        Assert.DoesNotContain(engine.SwapCandidates(week, 1, 1, true), c => c.Meal.Main!.FoodId == gone);
        Assert.True(engine.IsUnavailable(1, gone));
        Assert.False(engine.IsUnavailable(2, gone));
    }

    [Theory]
    [InlineData("Hypertension", false)]
    [InlineData("None", true)]
    public void Hypertension_leaves_out_a_dish_without_a_sodium_value(string condition, bool planned)
    {
        // cheap and rich in everything, so any plan would take it
        var nutrients = new Dictionary<string, double>
            { ["KCAL"] = 600, ["PROT"] = 40, ["CARB"] = 60, ["FAT"] = 15, ["FE"] = 12, ["VITA"] = 400, ["VITC"] = 40 };
        PlannerEngine With(Dictionary<string, double> n)
        {
            var dish = PlannerDishes.Build(new[] { new PlannerDishSource(500, "New dish", "Rice meal", 30, true, n, new List<string>()) });
            return new PlannerEngine(N, Dishes().Concat(dish).ToList(), 150, N.Pdri(Student(55, 55, "hold", condition)), null, null, false);
        }
        Assert.Equal(planned, FoodIds(With(nutrients).BuildWeek()).Contains(500));
        nutrients["NA"] = 200;
        Assert.Contains(500, FoodIds(With(nutrients).BuildWeek()));
    }

    [Fact]
    public void Blank_nutrients_are_allowed_but_negative_ones_are_not()
    {
        Assert.Null(BoardRules.OtherNutrientError(new double?[] { null, 0, 12.5 }));
        Assert.Equal(BoardRules.OtherNutrientMessage, BoardRules.OtherNutrientError(new double?[] { null, -1 }));
        Assert.Equal(BoardRules.NutrientTooHighMessage, BoardRules.OtherNutrientError(new double?[] { 10000 }));
    }

    // ---------- rebuilding around meals that stay ----------

    [Fact]
    public void With_nothing_to_keep_a_rebuild_is_a_plain_build()
    {
        Assert.Equal(FoodIds(Engine().BuildWeek()), FoodIds(Engine().Rebuild(Free(), PlannerEngine.AllPacked())));
    }

    [Theory]
    [InlineData(75)]
    [InlineData(100)]
    [InlineData(200)]
    public void On_campus_today_buys_a_breakfast(double budget)
    {
        var engine = Engine(budget);
        var day = engine.RebuildDay(engine.BuildWeek(), 4, false, new PlannerMeal?[5]);
        Assert.False(day[0].Packed);
        Assert.True(PlannerEngine.Totals(day).Price <= budget);
    }

    [Fact]
    public void Kept_meals_stay_in_their_slot_and_the_rest_fits_the_rules()
    {
        var engine = Engine();
        var week = engine.BuildWeek();
        var stay = Free();
        stay[0][1] = week[0][1].Meal;
        stay[3][2] = week[3][2].Meal;
        stay[5][3] = week[5][3].Meal;
        var recent = FoodIds(week).Distinct().ToDictionary(id => id, _ => 1.0);
        var fresh = Engine(options: new PlannerOptions { Recent = recent }).Rebuild(stay, PlannerEngine.AllPacked());

        Assert.Same(stay[0][1], fresh[0][1].Meal);
        Assert.Same(stay[3][2], fresh[3][2].Meal);
        Assert.Contains(fresh[5], r => ReferenceEquals(r.Meal, stay[5][3]));
        Assert.NotEqual(FoodIds(week), FoodIds(fresh));
        Assert.All(fresh, day =>
        {
            Assert.True(PlannerEngine.Totals(day).Price <= 150);
            Assert.InRange(day.Count, 4, 5);
        });
        Assert.All(FoodIds(fresh).GroupBy(id => id), g => Assert.True(g.Count() <= 2));
    }

    [Fact]
    public void A_day_whose_meals_all_stay_is_left_alone()
    {
        var engine = Engine();
        var week = engine.BuildWeek();
        var stay = Free();
        for (var s = 0; s < 4; s++) stay[2][s] = week[2][s].Meal;
        var again = engine.Rebuild(stay, PlannerEngine.AllPacked());
        Assert.Equal(week[2].Take(4).Select(r => r.Meal), again[2].Select(r => r.Meal));
    }

    [Fact]
    public void A_day_kept_meals_push_over_the_budget_gets_packed_meals()
    {
        var engine = Engine(60);
        var stay = new PlannerMeal?[5];
        stay[1] = engine.Compose(FoodSeed.FoodItems.First(f => f.Name == "Beef kaldereta").FoodId, 1);
        var day = engine.RebuildDay(engine.BuildWeek(), 0, true, stay);
        Assert.Same(stay[1], day[1].Meal);
        Assert.True(day[2].Packed && day[3].Packed);
    }

    [Fact]
    public void A_second_snack_that_stays_moves_up_when_nothing_fits_before_it()
    {
        var engine = Engine(60);
        var snack = Dishes().Where(d => d.Cat == "snack").OrderByDescending(d => d.Price).First();
        var stay = new PlannerMeal?[5];
        stay[1] = engine.Compose(FoodSeed.FoodItems.First(f => f.Name == "Beef kaldereta").FoodId, 1);
        stay[4] = engine.Compose(snack.FoodId, 0);
        var day = engine.RebuildDay(engine.BuildWeek(), 0, true, stay);
        Assert.Equal(4, day.Count);
        Assert.Same(stay[4], day[3].Meal);
    }

    [Fact]
    public void Only_the_dish_named_in_the_interview_has_a_seller()
    {
        Assert.Equal(new[] { "Pork sisig" },
            FoodSeed.FoodItems.Where(f => f.SoldAt != null).Select(f => f.Name).OrderBy(n => n));
    }
}
