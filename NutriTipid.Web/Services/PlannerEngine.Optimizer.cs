namespace NutriTipid.Web.Services;

/// <summary>
/// The planner's side of the Flask optimizer: the request it sends and the check of the answer. The dishes offered are
/// the ones the C# planner may use itself (on the board, not hidden, free of the student's allergens), and an answer
/// that breaks a rule is thrown away, so a plan never depends on the service being right.
/// </summary>
public partial class PlannerEngine
{
    private const double Cent = 0.005;

    /// <summary>The whole week. stay[day][slot] null = to be filled, days where every main slot stays are not built.</summary>
    public OptimizeRequest OptimizeWeek(PlannerMeal?[][] stay, bool[] packedDays)
    {
        return Request(Enumerable.Range(0, 7).Select(i => DayOf(i, packedDays[i], stay[i], stay[i].Take(4).Any(m => m == null), false)));
    }

    /// <summary>One day of a finished week around the meals that stay.</summary>
    public OptimizeRequest OptimizeOneDay(List<PlannerRow>[] week, int di, bool packedDay, PlannerMeal?[] stay, bool oneSnack)
    {
        return Request(Enumerable.Range(0, 7).Select(i => i == di
            ? DayOf(i, packedDay, stay, true, oneSnack)
            : DayOf(i, true, Slots(week[i]), false, false)));
    }

    private static PlannerMeal?[] Slots(List<PlannerRow> rows)
    {
        var slots = new PlannerMeal?[5];
        for (var s = 0; s < rows.Count; s++) slots[s] = rows[s].Meal;
        return slots;
    }

    private OptimizeRequest Request(IEnumerable<OptimizeDay> days)
    {
        var dishes = new List<OptimizeFood>();
        void Offer(IEnumerable<PlannerMeal> meals, string kind)
        {
            foreach (var m in meals.Where(Ok))
            {
                var food = FoodOf(m.Main!.N, m.Main.Price);
                food.Id = m.Main.FoodId;
                food.Kind = kind;
                food.Tag = TagOf(m);
                food.Recent = RecentPen(m);
                dishes.Add(food);
            }
        }
        Offer(_pool[1].Where(m => m.Cups == 1), "ulam");
        Offer(_pool[1].Where(m => m.Cups == 0), "ricemeal");
        Offer(_pool[3], "snack");
        return new OptimizeRequest
        {
            Refs = new OptimizeRefs
            {
                Kcal = _ref.Kcal, Protein = _ref.Protein, Iron = _ref.Iron, VitA = _ref.VitA, VitC = _ref.VitC,
                SodiumLimit = _ref.SodiumLimit, IronWeight = _wIron,
            },
            Base = FoodOf(PackedBreakfast.N, 0),
            Rice = _rice is { Live: true } ? FoodOf(_rice.N, _rice.Price) : null,
            MaxCups = ExtraRice ? 3 : 2,
            Dishes = dishes,
            Days = days.ToList(),
        };
    }

    private OptimizeDay DayOf(int day, bool packedDay, PlannerMeal?[] stay, bool build, bool oneSnack)
    {
        return new OptimizeDay
        {
            Build = build,
            Budget = BudgetOn(day),
            HomeBreakfast = packedDay,
            OneSnack = oneSnack,
            Unavailable = _unavailable.TryGetValue(day, out var gone) ? gone.ToList() : new List<int>(),
            Stay = stay.Select(m =>
            {
                if (m == null) return null;
                var food = FoodOf(m.N, m.Price);
                food.Id = m.Main?.FoodId;
                food.Tag = TagOf(m);
                food.Packed = m.Packed;
                return food;
            }).ToArray(),
        };
    }

    private static string? TagOf(PlannerMeal m) =>
        m.Key == null ? null : Liver.Contains(m.Key) ? "liver" : Processed.Contains(m.Key) ? "processed" : null;

    private static OptimizeFood FoodOf(PlannerNutrients n, double price) => new()
    {
        Price = price, Kcal = n.Kcal, Protein = n.Protein, Sodium = n.Sodium, Iron = n.Iron, VitA = n.VitA, VitC = n.VitC,
    };

    /// <summary>The answer as a week. Null when it is incomplete or breaks a rule.</summary>
    public List<PlannerRow>[]? ReadWeek(OptimizeResult? answer, PlannerMeal?[][] stay)
    {
        if (answer == null || answer.Days.Count != 7) return null;
        var week = new List<PlannerRow>[7];
        for (var i = 0; i < 7; i++)
        {
            if (stay[i].Take(4).All(m => m != null))
            {
                week[i] = stay[i].Where(m => m != null)
                    .Select((m, s) => new PlannerRow { Slot = Meals[s], Meal = m!, Packed = m!.Packed }).ToList();
                continue;
            }
            var rows = ReadDay(answer.Days[i], i, stay[i]);
            if (rows == null) return null;
            week[i] = rows;
        }
        // variety: 2 servings of a dish in a week, 1 of liver, 2 of processed meat. Meals that stay count but are never refused
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var m in stay.SelectMany(d => d)) if (m != null) Tally(used, m);
        for (var i = 0; i < 7; i++)
        {
            foreach (var row in week[i])
            {
                if (stay[i].Any(m => ReferenceEquals(m, row.Meal))) continue;
                if (!Allowed(row.Meal, used)) return null;
                Tally(used, row.Meal);
            }
        }
        return week;
    }

    /// <summary>One rebuilt day of the answer. Null when it is incomplete or breaks a rule.</summary>
    public List<PlannerRow>? ReadOneDay(OptimizeResult? answer, List<PlannerRow>[] week, int di, PlannerMeal?[] stay)
    {
        if (answer == null || answer.Days.Count != 7) return null;
        var rows = ReadDay(answer.Days[di], di, stay);
        if (rows == null) return null;
        var used = UsedExcept(week, di);
        foreach (var m in stay) if (m != null) Tally(used, m);
        foreach (var row in rows.Where(r => !stay.Any(m => ReferenceEquals(m, r.Meal))))
        {
            if (!Allowed(row.Meal, used)) return null;
            Tally(used, row.Meal);
        }
        return rows;
    }

    private List<PlannerRow>? ReadDay(OptimizedDay day, int di, PlannerMeal?[] stay)
    {
        if (day.Slots.Count is < 4 or > 5) return null;
        var rows = new List<PlannerRow>();
        for (var s = 0; s < day.Slots.Count; s++)
        {
            var slot = day.Slots[s];
            PlannerMeal? meal;
            if (slot.Stay is { } from)
            {
                meal = from is >= 0 and < 5 ? stay[from] : null;
            }
            else if (slot.Id is { } id)
            {
                meal = stay[s] == null ? FindMeal(s, id, slot.Cups) : null;
                if (meal != null && (!Ok(meal) || IsUnavailable(di, id))) return null;
            }
            else
            {
                meal = !slot.Packed ? null : s == 0 ? PackedBreakfast : PackedMeal;
            }
            if (meal == null) return null;
            rows.Add(new PlannerRow { Slot = Meals[s], Meal = meal, Packed = meal.Packed });
        }
        // every meal that stays is there, no dish twice, inside the budget
        if (stay.Any(m => m != null && !rows.Any(r => ReferenceEquals(r.Meal, m)))) return null;
        var fresh = rows.Where(r => r.Meal.Key != null && !stay.Contains(r.Meal)).Select(r => r.Meal.Key!).ToList();
        var kept = stay.Where(m => m?.Key != null).Select(m => m!.Key!).ToHashSet(StringComparer.Ordinal);
        if (fresh.Distinct(StringComparer.Ordinal).Count() != fresh.Count || fresh.Any(kept.Contains)) return null;
        var limit = Math.Max(BudgetOn(di), stay.Sum(m => m?.Price ?? 0));
        return rows.Sum(r => r.Meal.Price) > limit + Cent ? null : rows;
    }

    /// <summary>The candidates of a swap for the ranker, allergen conflicts left out.</summary>
    public RankRequest RankSwap(List<PlannerRow>[] week, int di, int slot, bool packedDay, IEnumerable<int> liked, int top)
    {
        var rows = week[di];
        double others = rows.Where((_, s) => s != slot).Sum(r => r.Meal.N.Kcal), carbs = rows.Where((_, s) => s != slot).Sum(r => r.Meal.N.Carbs);
        static RankFood Food(PlannerNutrients n, double price) => new()
        {
            Kcal = n.Kcal, Protein = n.Protein, Carbs = n.Carbs, Fat = n.Fat, Sodium = n.Sodium, Iron = n.Iron, VitA = n.VitA, VitC = n.VitC, Price = price,
        };
        return new RankRequest
        {
            Top = top,
            Current = Food(rows[slot].Meal.N, rows[slot].Meal.Price),
            Liked = liked.Select(id => _dishes.FirstOrDefault(d => d.FoodId == id)).Where(d => d != null && d.Key != PlannerDishes.PlainRice)
                .Select(d => Food(d!.N, d.Price)).ToList(),
            Candidates = SwapPool(week, di, slot, packedDay).Where(x => Ok(x.Meal)).Select(x =>
            {
                var food = Food(x.Meal.N, x.Meal.Price);
                food.Id = x.Meal.Main!.FoodId;
                food.Cups = x.Meal.Cups;
                food.DayScore = x.Score;
                var kcal = others + x.Meal.N.Kcal;
                food.CarbShare = kcal > 0 ? Math.Clamp((carbs + x.Meal.N.Carbs) * 4 / kcal, 0, 1.5) : 0;
                return food;
            }).ToList(),
        };
    }
}
