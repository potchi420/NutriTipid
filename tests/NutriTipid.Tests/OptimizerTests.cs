using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NutriTipid.Web.Data.Seed;
using NutriTipid.Web.Services;
using Xunit;

namespace NutriTipid.Tests;

/// <summary>The web app's side of the Flask optimizer: what it sends, which answers it accepts, and the fallback.</summary>
public class OptimizerTests
{
    private static readonly NutritionService N = new();

    private static List<PlannerDish> Dishes() => PlannerDishes.Build(FoodSeed.FoodItems.Select(f => new PlannerDishSource(
        f.FoodId, f.Name, LookupSeed.FoodCategories.First(c => c.CategoryId == f.CategoryId).Name, (double)f.Price, true,
        FoodSeed.FoodNutrients.Where(n => n.FoodId == f.FoodId).ToDictionary(
            n => LookupSeed.Nutrients.First(x => x.NutrientId == n.NutrientId).Code, n => (double)n.AmountPerServing),
        FoodSeed.FoodAllergens.Where(a => a.FoodId == f.FoodId)
            .Select(a => LookupSeed.Allergies.First(x => x.AllergyId == a.AllergyId).Name).ToList(), f.SoldAt)));

    private static PlannerEngine Engine(double budget = 150, string[]? allergies = null, PlannerOptions? options = null, string condition = "None") =>
        new(N, Dishes(), budget, N.Pdri(new ProfileInput(Age: 21, Sex: "F", Weight: 55, Height: 164, Activity: "1.375", Goal: "hold",
            TargetKg: 55, Conditions: new[] { condition })), allergies, LookupSeed.Allergies.Select(a => a.Name), false, options);

    private static PlannerMeal?[][] Free() => Enumerable.Range(0, 7).Select(_ => new PlannerMeal?[5]).ToArray();

    /// <summary>A valid answer: the week the C# planner builds, written the way the service answers.</summary>
    private static OptimizeResult AnswerOf(List<PlannerRow>[] week, PlannerMeal?[][] stay) => new()
    {
        Solver = "scipy.optimize.milp",
        Days = week.Select((rows, day) => new OptimizedDay
        {
            Built = true,
            Slots = rows.Select(r =>
            {
                var kept = Array.IndexOf(stay[day], r.Meal);
                return kept >= 0 ? new OptimizedSlot { Stay = kept }
                    : r.Packed ? new OptimizedSlot { Packed = true }
                    : new OptimizedSlot { Id = r.Meal.Main!.FoodId, Cups = r.Meal.Cups };
            }).ToList(),
        }).ToList(),
    };

    private static List<string> Names(IEnumerable<List<PlannerRow>> week) => week.SelectMany(d => d).Select(r => r.Meal.Name).ToList();

    [Fact]
    public void A_valid_answer_becomes_the_week()
    {
        var engine = Engine();
        var week = engine.BuildWeek();
        Assert.Equal(Names(week), Names(engine.ReadWeek(AnswerOf(week, Free()), Free())!));
    }

    [Fact]
    public void Meals_that_stay_keep_their_object()
    {
        var engine = Engine();
        var stay = Free();
        stay[2][1] = engine.BuildWeek()[2][1].Meal;
        var week = engine.Rebuild(stay, PlannerEngine.AllPacked());
        Assert.Same(stay[2][1], engine.ReadWeek(AnswerOf(week, stay), stay)![2][1].Meal);
    }

    [Fact]
    public void Answers_that_break_a_rule_are_refused()
    {
        var engine = Engine();
        var week = engine.BuildWeek();
        void Refused(Action<OptimizeResult> change)
        {
            var answer = AnswerOf(week, Free());
            change(answer);
            Assert.Null(engine.ReadWeek(answer, Free()));
        }
        Assert.Null(engine.ReadWeek(null, Free()));
        Refused(a => a.Days.RemoveAt(6));
        Refused(a => a.Days[1].Slots.RemoveRange(3, a.Days[1].Slots.Count - 3));
        Refused(a => a.Days[1].Slots[1] = new OptimizedSlot());
        Refused(a => a.Days[1].Slots[1] = new OptimizedSlot { Id = 9999, Cups = 1 });
        Refused(a => a.Days[1].Slots[1] = new OptimizedSlot { Stay = 1 });
        Refused(a => a.Days[1].Slots[1].Cups = 9);
        // the same dish twice in a day, and three times in a week
        Refused(a => a.Days[1].Slots[2] = a.Days[1].Slots[1]);
        Refused(a => { for (var d = 0; d < 3; d++) a.Days[d].Slots[1] = new OptimizedSlot { Id = Id("Lugaw") }; for (var d = 0; d < 3; d++) a.Days[d].Slots[2] = new OptimizedSlot { Id = Id("Champorado") }; });
        // over the budget
        Assert.Null(Engine(75).ReadWeek(AnswerOf(week, Free()), Free()));
    }

    [Fact]
    public void An_allergen_or_a_sold_out_dish_is_refused()
    {
        var week = Engine().BuildWeek();
        var answer = AnswerOf(week, Free());
        Assert.Null(Engine(allergies: new[] { "Egg", "Fish", "Soy", "Wheat", "Milk", "Shellfish", "Peanut" }).ReadWeek(answer, Free()));
        var gone = new Dictionary<int, HashSet<int>> { [0] = new() { week[0][1].Meal.Main!.FoodId } };
        Assert.Null(Engine(options: new PlannerOptions { Unavailable = gone }).ReadWeek(answer, Free()));
    }

    private static int Id(string name) => FoodSeed.FoodItems.First(f => f.Name == name).FoodId;

    [Fact]
    public void The_request_only_offers_dishes_the_student_may_have()
    {
        var hidden = Id("Pork sisig");
        var request = Engine(allergies: new[] { "Egg" }, options: new PlannerOptions
        {
            Hidden = new[] { hidden },
            Recent = new Dictionary<int, double> { [Id("Lugaw")] = 0.5 },
            DayBudgets = new Dictionary<int, double> { [2] = 40 },
        }, condition: "Anemia").OptimizeWeek(Free(), PlannerEngine.AllPacked());
        var egg = FoodSeed.FoodAllergens.Where(a => a.AllergyId == LookupSeed.Allergies.First(x => x.Name == "Egg").AllergyId).Select(a => a.FoodId).ToHashSet();
        Assert.NotEmpty(request.Dishes);
        Assert.DoesNotContain(request.Dishes, d => d.Id == hidden || egg.Contains(d.Id!.Value));
        Assert.Equal(request.Dishes.Count, request.Dishes.Select(d => d.Id).Distinct().Count());
        Assert.Equal(4, request.Refs.IronWeight);
        Assert.Equal("liver", request.Dishes.Single(d => d.Id == Id("Adobong atay")).Tag);
        Assert.Equal(new double[] { 150, 150, 40, 150, 150, 150, 150 }, request.Days.Select(d => d.Budget));
        Assert.All(request.Days, d => Assert.True(d.Build && d.HomeBreakfast));
    }

    [Fact]
    public void One_day_sends_the_others_as_they_are()
    {
        var engine = Engine();
        var week = engine.BuildWeek();
        var request = engine.OptimizeOneDay(week, 4, true, new PlannerMeal?[5], true);
        Assert.Equal(new[] { 4 }, request.Days.Select((d, i) => (d, i)).Where(x => x.d.Build).Select(x => x.i));
        Assert.True(request.Days[4].OneSnack);
        Assert.Equal(week[0][1].Meal.Main!.FoodId, request.Days[0].Stay[1]!.Id);
        Assert.Equal(week[0][1].Meal.Price, request.Days[0].Stay[1]!.Price);
        Assert.True(request.Days[0].Stay[0]!.Packed);
    }

    [Fact]
    public void The_ranked_order_is_followed_and_allergens_never_pass()
    {
        var engine = Engine(allergies: new[] { "Egg" });
        var week = engine.BuildWeek();
        var request = engine.RankSwap(week, 0, 1, true, new[] { Id("Chopsuey") }, 5);
        Assert.DoesNotContain(request.Candidates, c => c.Id == week[0][1].Meal.Main!.FoodId && c.Cups == week[0][1].Meal.Cups);
        Assert.Single(request.Liked);
        Assert.All(request.Candidates, c => Assert.InRange(c.CarbShare, 0.01, 1));
        var picks = request.Candidates.GroupBy(c => c.Id).Take(5).Select(g => new RankedDish(g.Key, g.First().Cups, 1)).Reverse().ToList();
        var egg = FoodSeed.FoodAllergens.First(a => a.AllergyId == LookupSeed.Allergies.First(x => x.Name == "Egg").AllergyId).FoodId;
        var shown = engine.SwapCandidates(week, 0, 1, true, 5, picks.Prepend(new RankedDish(egg, 1, 1)).ToList());
        Assert.Equal(picks.Select(p => p.Id), shown.Where(c => !c.Blocked).Select(c => c.Meal.Main!.FoodId));
        Assert.Equal(5, engine.SwapCandidates(week, 0, 1, true, 5).Count(c => !c.Blocked));
    }

    // ---------- the client ----------

    private sealed class Handler : HttpMessageHandler
    {
        public Func<HttpResponseMessage> Answer = () => throw new HttpRequestException("refused");
        public int Calls;
        public string? Key;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Calls++;
            Key = request.Headers.TryGetValues("X-Optimizer-Key", out var v) ? v.First() : null;
            return Task.FromResult(Answer());
        }
    }

    private static OptimizerClient Client(Handler handler, OptimizerState state, bool enabled = true) =>
        new(new HttpClient(handler), state, Options.Create(new OptimizerOptions { Enabled = enabled, Key = "k" }), NullLogger<OptimizerClient>.Instance);

    [Fact]
    public async Task When_the_service_is_off_it_is_asked_once_then_left_alone()
    {
        var handler = new Handler();
        var state = new OptimizerState();
        Assert.Null(await Client(handler, state).OptimizeAsync(new OptimizeRequest()));
        Assert.Null(await Client(handler, state).OptimizeAsync(new OptimizeRequest()));
        Assert.Null(await Client(handler, state).RankAsync(new RankRequest()));
        Assert.Equal(1, handler.Calls);
        // the console's check finds it again
        handler.Answer = () => new HttpResponseMessage(HttpStatusCode.OK);
        Assert.True(await Client(handler, state).OnlineAsync());
        Assert.False(state.Resting);
        Assert.False(await Client(handler, state, enabled: false).OnlineAsync());
    }

    [Fact]
    public async Task An_answer_is_read_and_an_error_or_garbage_is_not()
    {
        var handler = new Handler();
        HttpResponseMessage Json(string text, HttpStatusCode code = HttpStatusCode.OK) =>
            new(code) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        handler.Answer = () => Json("{\"ok\":true,\"solver\":\"x\",\"ms\":12,\"days\":[{\"built\":true,\"slots\":[{\"packed\":true},{\"id\":5,\"cups\":2},{\"stay\":2}]}]}");
        var result = await Client(handler, new OptimizerState()).OptimizeAsync(new OptimizeRequest());
        Assert.Equal((12, 5, 2, 2), (result!.Ms, result.Days[0].Slots[1].Id, result.Days[0].Slots[1].Cups, result.Days[0].Slots[2].Stay));
        Assert.Equal("k", handler.Key);
        handler.Answer = () => Json("{\"message\":\"no\"}", HttpStatusCode.BadRequest);
        Assert.Null(await Client(handler, new OptimizerState()).OptimizeAsync(new OptimizeRequest()));
        handler.Answer = () => Json("<html>");
        Assert.Null(await Client(handler, new OptimizerState()).OptimizeAsync(new OptimizeRequest()));
    }
}
