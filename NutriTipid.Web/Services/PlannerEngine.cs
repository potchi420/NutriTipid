using System.Globalization;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Data.Seed;

namespace NutriTipid.Web.Services;

/// <summary>The eight nutrient values the planner carries (NUT in the planner script).</summary>
public struct PlannerNutrients
{
    public double Kcal;
    public double Protein;
    public double Carbs;
    public double Fat;
    public double Sodium;
    public double Iron;
    public double VitA;
    public double VitC;

    public void Add(in PlannerNutrients o)
    {
        Kcal += o.Kcal;
        Protein += o.Protein;
        Carbs += o.Carbs;
        Fat += o.Fat;
        Sodium += o.Sodium;
        Iron += o.Iron;
        VitA += o.VitA;
        VitC += o.VitC;
    }
}

/// <summary>A board dish as fed to <see cref="PlannerDishes.Build"/>. Nutrients are keyed by Nutrient.Code.</summary>
public record PlannerDishSource(
    int FoodId,
    string Name,
    string CategoryName,
    double Price,
    bool Active,
    IReadOnlyDictionary<string, double> Nutrients,
    IReadOnlyList<string> Allergens,
    string? SoldAt = null, string? Serving = null, double? Grams = null);

/// <summary>One dish of the planner's DISHES list, or one part of a meal (rice times n cups).</summary>
public class PlannerDish
{
    public int FoodId;
    public string Key = string.Empty;
    public string Name = string.Empty;
    public string Cat = string.Empty;
    public double Price;
    public bool Live = true;
    /// <summary>False when nobody entered a sodium value. Such a dish counts 0 mg, so hypertension leaves it out.</summary>
    public bool SodiumKnown = true;
    public IReadOnlyList<string> Al = Array.Empty<string>();
    public PlannerNutrients N;
    public string? Serving;
    public double? Grams;
    public string? Method;
    public string? SourceIds;
    public string? Note;
    public string Dot = string.Empty;
    public string Color = string.Empty;
    public string? Ink;
    public string? Img;
    /// <summary>Canteen, Carinderia or Both, null when not recorded.</summary>
    public string? SoldAt;
}

/// <summary>A meal: one dish, or rice plus one dish (mealOf), or one of the two packed placeholders.</summary>
public class PlannerMeal
{
    public string Name = string.Empty;
    public double Price;
    public PlannerNutrients N;
    public List<string> Al = new();
    public List<PlannerDish> Parts = new();
    public int Cups;
    public PlannerDish? Base;
    public string Cat = string.Empty;
    public string Dot = string.Empty;
    public string Color = string.Empty;
    public string? Ink;
    public string? Img;
    /// <summary>keys[0] in the script: the lower-cased non-rice dish, used by the variety rules. Null = none.</summary>
    public string? Key;
    public bool Packed;
    public bool Empty;
    public bool Assumed;

    /// <summary>The dish that names the meal (the last part). Null for the packed placeholders.</summary>
    public PlannerDish? Main => Parts.Count > 0 ? Parts[Parts.Count - 1] : null;
}

public class PlannerRow
{
    public string Slot = string.Empty;
    public PlannerMeal Meal = null!;
    public bool Packed;
    public bool Swapped;
    /// <summary>The student keeps this meal when the week is rebuilt.</summary>
    public bool Kept;
    /// <summary>Confirmed as eaten.</summary>
    public bool Confirmed;
}

/// <summary>Day or week-average totals (totals() in the script).</summary>
public struct PlannerTotals
{
    public double Price;
    public PlannerNutrients N;
}

public record PlannerBoost(string Key, string Title, string Sub, List<PlannerMeal> Items);

public class PlannerSummary
{
    public List<PlannerTotals> Days = new();
    public double WeekCost;
    public double WeekFnriSum;
    public int FnriScore;
    public double AvgKcal;
    public string FnriWeak = string.Empty;
    public string PackedNote = string.Empty;
    /// <summary>Empty when the week reaches 90% of the energy target.</summary>
    public string CoverNote = string.Empty;
    public PlannerBoost? Boost;
}

public record PlannerCandidate(PlannerMeal Meal, bool Blocked, string Reason);

/// <summary>
/// What the engine knows beyond the script's inputs. Hidden: dishes the student does not want. Recent: FoodId to a
/// score penalty for dishes of earlier weeks, so the next week is not the same one again. All are empty by default.
/// </summary>
public class PlannerOptions
{
    public IReadOnlyCollection<int> Hidden { get; init; } = Array.Empty<int>();
    public IReadOnlyDictionary<int, double> Recent { get; init; } = new Dictionary<int, double>();
    /// <summary>Day (0 to 6) to a budget of its own, for a day with less money than usual.</summary>
    public IReadOnlyDictionary<int, double> DayBudgets { get; init; } = new Dictionary<int, double>();
    /// <summary>Day (0 to 6) to the dishes the student could not buy that day.</summary>
    public IReadOnlyDictionary<int, HashSet<int>> Unavailable { get; init; } = new Dictionary<int, HashSet<int>>();
}

/// <summary>Turns board rows into the planner's DISHES list. No database.</summary>
public static class PlannerDishes
{
    public const string PlainRice = "Plain rice";

    private static readonly string[] ExtraDots = { "#8A6D1B", "#3E8E7E", "#7A4A21", "#4C7A45", "#2E7D5B", "#A34A24" };

    private static readonly Dictionary<int, FoodItem> Seed = FoodSeed.FoodItems.ToDictionary(f => f.FoodId);

    // VIS in the planner script, keyed by catalogue name (the old prototype names already resolved).
    private static readonly Dictionary<string, (string Dot, string Color, string? Ink, string Img)> Visuals = new()
    {
        ["Lugaw"] = ("L", "#8A6D1B", null, "/assets/img/dishes/lugaw.jpg"),
        ["Arroz caldo"] = ("A", "#1F9D55", null, "/assets/img/dishes/arroz-caldo.jpg"),
        ["Fried egg"] = ("E", "#B7791F", null, "/assets/img/dishes/fried-egg.jpg"),
        ["Chicken tinola"] = ("T", "#3E8E7E", null, "/assets/img/dishes/tinola.jpg"),
        ["Chicken adobo"] = ("A", "#5F6F65", null, "/assets/img/dishes/adobo.jpg"),
        ["Pork menudo"] = ("M", "#7A4A21", null, "/assets/img/dishes/menudo.jpg"),
        ["Pork sinigang"] = ("S", "#2E7D5B", null, "/assets/img/dishes/sinigang-baboy.jpg"),
        ["Ginisang monggo"] = ("M", "#E8A415", "#1A2E22", "/assets/img/dishes/monggo.webp"),
        ["Adobong kangkong"] = ("K", "#4C7A45", null, "/assets/img/dishes/adobong-kangkong.jpg"),
        ["Beef kaldereta"] = ("C", "#A34A24", null, "/assets/img/dishes/kaldereta.jpg"),
        ["Chopsuey"] = ("C", "#6B8F71", null, "/assets/img/dishes/chop-suey.jpg"),
        ["Sinigang na hipon"] = ("H", "#E0876A", "#1A2E22", "/assets/img/dishes/sinigang na hipon.webp"),
        ["Sinigang na bangus"] = ("F", "#4A7E96", "#FFFFFF", "/assets/img/dishes/sinigang-bangus.jpg"),
        ["Champorado"] = ("C", "#7A4A21", null, "/assets/img/dishes/champorado.jpg"),
        ["Beef pares"] = ("P", "#A34A24", null, "/assets/img/dishes/pares.jpg"),
        ["Pinakbet"] = ("P", "#4C7A45", null, "/assets/img/dishes/pinakbet.jpg"),
    };

    /// <summary>
    /// Catalogue dishes first (id order, the order of foods.js), then admin-added ones. A catalogue dish keeps its
    /// original name as Key, and its serving text, grams and source notes come from the seed like foods.js. An
    /// admin-added dish counts the nutrients the admin entered, the rest are 0.
    /// </summary>
    public static List<PlannerDish> Build(IEnumerable<PlannerDishSource> sources)
    {
        var list = new List<PlannerDish>();
        foreach (var s in sources.OrderBy(x => x.FoodId))
        {
            var d = new PlannerDish
            {
                FoodId = s.FoodId,
                Name = s.Name,
                Cat = BoardRules.CatKey(s.CategoryName),
                Price = s.Price,
                Live = s.Active,
                SoldAt = s.SoldAt,
                Serving = s.Serving,
                Grams = s.Grams,
                Al = s.Allergens.ToList(),
            };
            double Get(string code) => s.Nutrients.TryGetValue(code, out var v) ? v : 0;
            d.N.Kcal = Get("KCAL");
            d.N.Protein = Get("PROT");
            d.N.Carbs = Get("CARB");
            d.N.Fat = Get("FAT");
            d.N.Sodium = Get("NA");
            d.N.Iron = Get("FE");
            d.N.VitA = Get("VITA");
            d.N.VitC = Get("VITC");
            d.SodiumKnown = s.Nutrients.ContainsKey("NA");

            if (Seed.TryGetValue(s.FoodId, out var seed))
            {
                d.Key = seed.Name;
                d.Serving = s.Serving ?? seed.ServingDescription;
                d.Grams = s.Grams ?? (double)seed.ServingGrams;
                d.Method = seed.DataMethod == "Direct" ? "PhilFCT direct" : seed.DataMethod == "Computed" ? "PhilFCT computed" : seed.DataMethod;
                d.SourceIds = seed.SourceRefs ?? string.Empty;
                d.Note = seed.Notes ?? string.Empty;
                if (Visuals.TryGetValue(seed.Name, out var v))
                {
                    d.Dot = v.Dot;
                    d.Color = v.Color;
                    d.Ink = v.Ink;
                    d.Img = v.Img;
                }
                else
                {
                    SetLetterDot(d, seed.Name);
                }
            }
            else
            {
                d.Key = s.Name;
                SetLetterDot(d, s.Name);
            }
            list.Add(d);
        }
        return list;
    }

    private static void SetLetterDot(PlannerDish d, string name)
    {
        var code = 0;
        foreach (var ch in name)
        {
            code = (code + ch) % ExtraDots.Length;
        }
        d.Dot = name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : string.Empty;
        d.Color = ExtraDots[code];
    }
}

/// <summary>
/// C# port of the planner script (static original: pages/planner.html). Pure: no database, clock or randomness, so
/// the same dishes, budget, references, allergies and extra rice choice always give the same week. Constants,
/// iteration order, tie-breaks and rounding follow the script; names in comments are the script's functions.
/// Added since: PlannerOptions, meals that stay in place while the rest is rebuilt (Rebuild), and four times the
/// weight on iron for anemia. Without those the result is the script's.
/// </summary>
public partial class PlannerEngine
{
    public static readonly string[] Days = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    public static readonly string[] Meals = { "Breakfast", "Lunch", "Dinner", "Snack", "Snack" };
    private static readonly int[] Kind = { 0, 1, 2, 3, 3 };
    private static readonly string[] MainCats = { "ulam", "veggie", "egg", "seafood" };

    public const double BfastShare = 0.25;
    private const double BfastSodium = 300;
    private const double WKcal = 1.5;
    private const double WCost = 0.5;
    private const double WRep = 0.4;
    private static readonly double[] NCap = { 0.4, 0.5, 0.5, 0.25 };
    private static readonly double[] SlotShare = { 0.4, 0.4, 0.4, 0.2 };
    private const string LiverTally = "#liver";
    private const string ProcTally = "#proc";
    private static readonly HashSet<string> Liver = new() { "adobong atay", "pork igado" };
    private static readonly HashSet<string> Processed = new() { "hotdog", "sliced ham", "longganisa", "tocino", "corned beef guisado" };

    private readonly NutritionService _nutrition;
    private readonly List<PlannerDish> _dishes;
    private readonly PdriRefs _ref;
    private readonly List<string> _mine;
    private readonly List<string> _known;
    private readonly PlannerDish? _rice;
    private readonly List<PlannerMeal>[] _pool = new List<PlannerMeal>[4];
    private readonly Dictionary<PlannerMeal, bool> _okCache = new();
    private readonly HashSet<int> _hidden;
    private readonly IReadOnlyDictionary<int, double> _recent;
    private readonly double _wIron;
    private readonly IReadOnlyDictionary<int, double> _dayBudgets;
    private readonly IReadOnlyDictionary<int, HashSet<int>> _unavailable;
    private bool _probing;

    public PlannerMeal PackedBreakfast { get; }
    public PlannerMeal PackedMeal { get; }
    public double Budget { get; }
    public bool ExtraRice { get; }

    /// <param name="dishes">From PlannerDishes.Build.</param>
    /// <param name="budget">Pesos a day, see <see cref="BudgetFor"/>.</param>
    /// <param name="refs">NutritionService.Pdri of the profile.</param>
    /// <param name="allergies">The profile's allergy list.</param>
    /// <param name="knownAllergens">Allergy table names (the script's admin lookup).</param>
    public PlannerEngine(NutritionService nutrition, List<PlannerDish> dishes, double budget, PdriRefs refs,
        IEnumerable<string?>? allergies, IEnumerable<string?>? knownAllergens, bool extraRice, PlannerOptions? options = null)
    {
        _hidden = new HashSet<int>(options?.Hidden ?? Array.Empty<int>());
        _recent = options?.Recent ?? new Dictionary<int, double>();
        _dayBudgets = options?.DayBudgets ?? new Dictionary<int, double>();
        _unavailable = options?.Unavailable ?? new Dictionary<int, HashSet<int>>();
        _wIron = refs.Anemia ? 4 : 1;
        _nutrition = nutrition;
        _dishes = dishes;
        _ref = refs;
        _known = (knownAllergens ?? Array.Empty<string>()).Select(x => x ?? string.Empty).ToList();
        _mine = nutrition.Allergies(allergies, _known);
        Budget = budget;
        ExtraRice = extraRice;
        foreach (var d in dishes)
        {
            if (d.Key == PlannerDishes.PlainRice) _rice = d;
        }

        PackedBreakfast = new PlannerMeal { Name = "Breakfast from home", Dot = "B", Color = "#5F6F65", Packed = true, Assumed = true };
        PackedBreakfast.N = HomeBreakfast(refs);
        PackedMeal = new PlannerMeal { Name = "Packed from home", Dot = "B", Color = "#5F6F65", Packed = true, Empty = true };

        BuildPools();
    }

    /// <summary>The estimate for a breakfast eaten at home: a quarter of the day's references.</summary>
    public static PlannerNutrients HomeBreakfast(PdriRefs refs)
    {
        var n = new PlannerNutrients
        {
            Kcal = JsRound(refs.Kcal * BfastShare),
            Protein = JsRound(refs.Protein * BfastShare * 10) / 10,
            Iron = JsRound(refs.Iron * BfastShare * 10) / 10,
            VitA = JsRound(refs.VitA * BfastShare),
            VitC = JsRound(refs.VitC * BfastShare * 10) / 10,
            Sodium = BfastSodium,
        };
        n.Carbs = JsRound((n.Kcal - n.Protein * 4) * 0.7 / 4 * 10) / 10;
        n.Fat = JsRound((n.Kcal - n.Protein * 4) * 0.3 / 9 * 10) / 10;
        return n;
    }

    /// <summary>The script's budget: the saved one rounded when it is at least 50, else 100.</summary>
    public static double BudgetFor(double? saved)
    {
        return saved.HasValue && saved.Value >= 50 ? JsRound(saved.Value) : 100;
    }

    // ---------- pools ----------

    private static double JsRound(double n) => Math.Floor(n + 0.5);

    private static double R1(double n) => JsRound(n * 10) / 10;

    private static PlannerMeal MealOf(int cups, params PlannerDish[] parts)
    {
        var main = parts[parts.Length - 1];
        var m = new PlannerMeal();
        foreach (var p in parts)
        {
            m.Parts.Add(p);
            m.Price += p.Price;
            m.N.Add(p.N);
            foreach (var a in p.Al)
            {
                if (!m.Al.Contains(a)) m.Al.Add(a);
            }
        }
        m.N.Kcal = R1(m.N.Kcal);
        m.N.Protein = R1(m.N.Protein);
        m.N.Carbs = R1(m.N.Carbs);
        m.N.Fat = R1(m.N.Fat);
        m.N.Sodium = R1(m.N.Sodium);
        m.N.Iron = R1(m.N.Iron);
        m.N.VitA = R1(m.N.VitA);
        m.N.VitC = R1(m.N.VitC);
        m.Name = parts.Length > 1
            ? main.Name + (cups > 1 ? " + " + Text(cups) + " cups rice" : " + rice")
            : main.Name;
        m.Cups = parts.Length > 1 ? cups : 0;
        if (parts.Length > 1) m.Base = main;
        m.Cat = main.Cat;
        m.Dot = main.Dot;
        m.Color = main.Color;
        m.Ink = main.Ink;
        m.Img = main.Img;
        m.Key = main.Key == PlannerDishes.PlainRice ? null : main.Key.ToLowerInvariant();
        return m;
    }

    private PlannerDish RiceOf(int n)
    {
        var rice = _rice!;
        var p = new PlannerDish
        {
            FoodId = rice.FoodId,
            Name = n > 1 ? PlannerDishes.PlainRice + " x" + Text(n) : PlannerDishes.PlainRice,
            Key = PlannerDishes.PlainRice,
            Price = rice.Price * n,
            Cat = rice.Cat,
            Al = rice.Al,
            Serving = n > 1 ? Text(n) + " cups cooked" : rice.Serving,
            Grams = rice.Grams.HasValue ? rice.Grams.Value * n : 0,
            Method = rice.Method,
            SourceIds = rice.SourceIds,
            Note = rice.Note,
        };
        p.N.Kcal = rice.N.Kcal * n;
        p.N.Protein = rice.N.Protein * n;
        p.N.Carbs = rice.N.Carbs * n;
        p.N.Fat = rice.N.Fat * n;
        p.N.Sodium = rice.N.Sodium * n;
        p.N.Iron = rice.N.Iron * n;
        p.N.VitA = rice.N.VitA * n;
        p.N.VitC = rice.N.VitC * n;
        return p;
    }

    private void BuildPools()
    {
        var maxCups = ExtraRice ? 3 : 2;
        _pool[0] = new List<PlannerMeal>();
        _pool[1] = new List<PlannerMeal>();
        _pool[3] = new List<PlannerMeal>();
        foreach (var d in _dishes)
        {
            if (!d.Live || IsLeftOut(d)) continue;
            if (d.Cat == "rice" && d.Key != PlannerDishes.PlainRice)
            {
                _pool[0].Add(MealOf(0, d));
                _pool[1].Add(MealOf(0, d));
            }
            else if (d.Cat == "snack")
            {
                _pool[3].Add(MealOf(0, d));
            }
            else if (MainCats.Contains(d.Cat) && _rice != null && _rice.Live)
            {
                for (var c = 1; c <= maxCups; c++) _pool[1].Add(MealOf(c, RiceOf(c), d));
            }
        }
        _pool[2] = _pool[1];
    }

    /// <summary>
    /// Hidden by the student (never plain rice, every ulam needs it), or without a sodium value while the student has
    /// hypertension.
    /// </summary>
    private bool IsLeftOut(PlannerDish d)
    {
        return (d.Key != PlannerDishes.PlainRice && _hidden.Contains(d.FoodId)) || (_ref.Hypertension && !d.SodiumKnown);
    }

    /// <summary>The pesos for one day: its own budget when it has one, else the daily budget.</summary>
    public double BudgetOn(int day) => _dayBudgets.TryGetValue(day, out var v) ? v : Budget;

    public double? OwnBudgetOn(int day) => _dayBudgets.TryGetValue(day, out var v) ? v : null;

    public bool IsUnavailable(int day, int foodId) => _unavailable.TryGetValue(day, out var set) && set.Contains(foodId);

    private List<PlannerMeal> PoolFor(int slot) => _pool[Kind[slot]];

    /// <summary>The meal of that dish in the slot's pool, or null when the slot cannot take it.</summary>
    public PlannerMeal? FindMeal(int slot, int foodId, int cups)
    {
        return PoolFor(slot).FirstOrDefault(m => m.Main!.FoodId == foodId && m.Cups == cups);
    }

    /// <summary>
    /// A stored meal rebuilt from its dish and rice cups. Null when the dish (or the rice) is gone, or off the board
    /// unless allowOff (a meal that was already eaten).
    /// </summary>
    public PlannerMeal? Compose(int foodId, int cups, bool allowOff = false)
    {
        var d = _dishes.FirstOrDefault(x => x.FoodId == foodId);
        if (d == null || !(d.Live || allowOff)) return null;
        if (cups <= 0) return MealOf(0, d);
        if (_rice == null || !(_rice.Live || allowOff)) return null;
        return MealOf(cups, RiceOf(cups), d);
    }

    public int? RiceFoodId => _rice?.FoodId;

    public bool IsLive(int foodId) => _dishes.Any(d => d.FoodId == foodId && d.Live);

    public bool IsLeftOutFood(int foodId) => _dishes.Any(d => d.FoodId == foodId && IsLeftOut(d));

    // ---------- allergens ----------

    public List<string> ConflictsOf(PlannerMeal m)
    {
        if (_mine.Count == 0) return new List<string>();
        var has = _nutrition.NormalizeAllergens(m.Al, _known);
        return _mine.Where(a => has.Contains(a)).ToList();
    }

    public bool Ok(PlannerMeal m)
    {
        if (!_okCache.TryGetValue(m, out var ok))
        {
            ok = ConflictsOf(m).Count == 0;
            _okCache[m] = ok;
        }
        return ok;
    }

    // ---------- variety ----------

    private static int Count(Dictionary<string, int> used, string key) => used.TryGetValue(key, out var n) ? n : 0;

    private static void Tally(Dictionary<string, int> used, PlannerMeal m)
    {
        var k = m.Key;
        if (k == null) return;
        used[k] = Count(used, k) + 1;
        if (Liver.Contains(k)) used[LiverTally] = Count(used, LiverTally) + 1;
        if (Processed.Contains(k)) used[ProcTally] = Count(used, ProcTally) + 1;
    }

    private static Dictionary<string, int> UsedExcept(List<PlannerRow>?[] week, int skip)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var j = 0; j < week.Length; j++)
        {
            var rows = week[j];
            if (j == skip || rows == null) continue;
            foreach (var r in rows) Tally(used, r.Meal);
        }
        return used;
    }

    private static bool Allowed(PlannerMeal m, Dictionary<string, int> used)
    {
        var k = m.Key;
        if (k == null) return true;
        if (Count(used, k) >= 2) return false;
        if (Liver.Contains(k) && Count(used, LiverTally) >= 1) return false;
        if (Processed.Contains(k) && Count(used, ProcTally) >= 2) return false;
        return true;
    }

    private static bool ComboOk(PlannerMeal[] day, int len, Dictionary<string, int> used)
    {
        var t = new Dictionary<string, int>(used, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < len; i++)
        {
            var k = day[i].Key;
            if (k != null && (Count(t, k) >= 2 || seen.Contains(k))) return false;
            if (k != null) seen.Add(k);
            Tally(t, day[i]);
            if (Count(t, LiverTally) > 1 || Count(t, ProcTally) > 2) return false;
        }
        return true;
    }

    // ---------- scoring ----------

    private double MealNutr(PlannerMeal m, int s)
    {
        var c = NCap[s];
        return Math.Min(c, m.N.Protein / _ref.Protein) + _wIron * Math.Min(c, m.N.Iron / _ref.Iron) +
            Math.Min(c, m.N.VitA / _ref.VitA) + Math.Min(c, m.N.VitC / _ref.VitC);
    }

    /// <summary>The penalty for a dish of an earlier week, 0 while the budget is probed.</summary>
    private double RecentPen(PlannerMeal m)
    {
        if (_probing || _recent.Count == 0 || m.Key == null || m.Main == null) return 0;
        return _recent.TryGetValue(m.Main.FoodId, out var v) ? v : 0;
    }

    private double Solo(PlannerMeal m, int s, double budget)
    {
        return MealNutr(m, s) - RecentPen(m) + WKcal * Math.Min(1, m.N.Kcal / (_ref.Kcal * 0.35)) - WCost * m.Price / budget - 0.15 * m.Price / (budget * SlotShare[s]);
    }

    private double EnergyPen(double kcal)
    {
        var r = kcal / _ref.Kcal;
        if (r < 0.9) return 1 + 60 * (0.9 - r);
        if (r > 1.1) return 10 * (r - 1.1);
        return 0.8 * Math.Abs(r - 1);
    }

    private double DayEval(PlannerMeal[] day, int len, bool packedDay, Dictionary<string, int> used, double budget)
    {
        double cost = 0, kcal = 0, sod = 0, pen = 0, pr = 0, ir = 0, va = 0, vc = 0;
        for (var i = 0; i < len; i++)
        {
            var m = day[i];
            cost += m.Price; kcal += m.N.Kcal; sod += m.N.Sodium;
            pr += m.N.Protein; ir += m.N.Iron; va += m.N.VitA; vc += m.N.VitC;
            pen += 0.15 * m.Price / (budget * SlotShare[Kind[i]]);
            if (m.Key != null) pen += WRep * Count(used, m.Key) + RecentPen(m);
            if (m.Packed && (i > 0 || !packedDay)) pen += 5;
        }
        var sc = Math.Min(1, pr / _ref.Protein) + _wIron * Math.Min(1, ir / _ref.Iron) + Math.Min(1, va / _ref.VitA) + Math.Min(1, vc / _ref.VitC);
        sc -= EnergyPen(kcal);
        sc -= WCost * cost / budget + pen;
        if (sod > _ref.SodiumLimit) sc -= 6 + (sod - _ref.SodiumLimit) / _ref.SodiumLimit * 4;
        if (cost > budget) sc -= 10 + (cost - budget) / budget * 10;
        return sc;
    }

    // ---------- day builder ----------

    private List<PlannerMeal> Shortlist(List<PlannerMeal> list, int s, Dictionary<string, int> used, double budget)
    {
        var pool = list.Where(m => Ok(m) && Allowed(m, used) && m.Price <= budget).ToList();
        var result = new List<PlannerMeal>();
        void Take(Func<PlannerMeal, PlannerMeal, double> cmp, int n)
        {
            var order = Comparer<PlannerMeal>.Create((a, b) =>
            {
                var v = cmp(a, b);
                if (v < 0) return -1;
                if (v > 0) return 1;
                return string.CompareOrdinal(a.Name, b.Name);
            });
            foreach (var m in pool.OrderBy(x => x, order).Take(n))
            {
                if (!result.Contains(m)) result.Add(m);
            }
        }
        Take((a, b) => Solo(b, s, budget) - Solo(a, s, budget), 14);
        Take((a, b) => b.N.Kcal / b.Price - a.N.Kcal / a.Price, 8);
        Take((a, b) => b.N.Kcal - a.N.Kcal, 6);
        Take((a, b) => a.Price - b.Price, 6);
        result.Add(s == 0 ? PackedBreakfast : PackedMeal);
        return result;
    }

    private List<PlannerRow> BuildDay(List<PlannerRow>?[] week, int di, bool packedDay, double budget)
    {
        var used = UsedExcept(week, di);
        var p0 = packedDay ? new List<PlannerMeal> { PackedBreakfast } : Shortlist(_pool[0], 0, used, budget);
        var p1 = Shortlist(_pool[1], 1, used, budget);
        var p3 = Shortlist(_pool[3], 3, used, budget);

        // snack sets: one snack, or two real ones
        var so = new List<(PlannerMeal A, PlannerMeal? B, double Price)>();
        for (var i = 0; i < p3.Count; i++)
        {
            var m = p3[i];
            so.Add((m, null, m.Price));
            for (var j = i + 1; j < p3.Count; j++)
            {
                if (!m.Packed && !p3[j].Packed) so.Add((m, p3[j], m.Price + p3[j].Price));
            }
        }

        var day = new PlannerMeal[5];
        PlannerMeal[]? best = null;
        var bestScore = double.NegativeInfinity;
        for (var a = 0; a < p0.Count; a++)
        {
            for (var b = 0; b < p1.Count; b++)
            {
                if (p0[a].Price + p1[b].Price > budget) continue;
                for (var c = b; c < p1.Count; c++)
                {
                    if (c == b && !p1[c].Packed) continue;
                    var baseCost = p0[a].Price + p1[b].Price + p1[c].Price;
                    if (baseCost > budget) continue;
                    for (var d = 0; d < so.Count; d++)
                    {
                        var sp = so[d];
                        if (baseCost + sp.Price > budget) continue;
                        day[0] = p0[a];
                        day[1] = p1[b];
                        day[2] = p1[c];
                        day[3] = sp.A;
                        var len = 4;
                        if (sp.B != null) day[len++] = sp.B;
                        var sc = DayEval(day, len, packedDay, used, budget);
                        if (sc > bestScore && ComboOk(day, len, used))
                        {
                            bestScore = sc;
                            best = day.Take(len).ToArray();
                        }
                    }
                }
            }
        }
        best ??= new[] { PackedBreakfast, PackedMeal, PackedMeal, PackedMeal };
        return best.Select((m, s) => new PlannerRow { Slot = Meals[s], Meal = m, Packed = m.Packed }).ToList();
    }

    /// <summary>buildDay(di): the best day given the rest of the week.</summary>
    public List<PlannerRow> BuildDay(List<PlannerRow>[] week, int di, bool packedDay)
    {
        return BuildDay((List<PlannerRow>?[])week, di, packedDay, Budget);
    }

    private List<PlannerRow>[] BuildWeek(bool[] packedDays, double budget)
    {
        var week = new List<PlannerRow>?[7];
        for (var i = 0; i < 7; i++) week[i] = BuildDay(week, i, packedDays[i], budget);
        return week!;
    }

    /// <summary>The seven days, built Monday to Sunday.</summary>
    public List<PlannerRow>[] BuildWeek(bool[]? packedDays = null)
    {
        return BuildWeek(packedDays ?? AllPacked(), Budget);
    }

    public static bool[] AllPacked() => new[] { true, true, true, true, true, true, true };

    // ---------- rebuilding around meals that stay ----------

    /// <summary>
    /// One day around the meals that stay. stay has five slots, null = free. A second snack only stays together with
    /// something in the first snack slot. Meals that stay are never refused, so a day they already push over the
    /// budget gets packed meals in its free slots.
    /// </summary>
    private List<PlannerRow> BuildDayAround(List<PlannerRow>?[] week, int di, bool packedDay, PlannerMeal?[] stay, bool oneSnack)
    {
        // at least 1 peso, the scores divide by it
        var budget = Math.Max(1, BudgetOn(di));
        var used = UsedExcept(week, di);
        var taken = new Dictionary<string, int>(used, StringComparer.Ordinal);
        foreach (var m in stay)
        {
            if (m != null) Tally(taken, m);
        }
        var limit = Math.Max(BudgetOn(di), stay.Sum(m => m?.Price ?? 0));
        List<PlannerMeal> Options(int slot, int kind, bool home) =>
            stay[slot] != null ? new List<PlannerMeal> { stay[slot]! }
            : home ? new List<PlannerMeal> { PackedBreakfast }
            : Shortlist(_pool[kind].Where(m => !IsUnavailable(di, m.Main!.FoodId)).ToList(), kind, taken, Math.Max(1, limit));
        var p0 = Options(0, 0, packedDay);
        // "On campus today?" is the student's own call: buy the breakfast whenever one fits
        if (!packedDay && stay[0] == null && p0.Count > 1) p0.RemoveAll(m => m.Packed);
        var p1 = Options(1, 1, false);
        var p2 = Options(2, 2, false);
        var p3 = Options(3, 3, false);
        var p4 = Options(4, 3, false);

        var so = new List<(PlannerMeal A, PlannerMeal? B, double Price)>();
        foreach (var a in p3)
        {
            if (stay[4] == null) so.Add((a, null, a.Price));
            for (var j = 0; j < p4.Count && !(oneSnack && stay[4] == null); j++)
            {
                var b = p4[j];
                // two free snacks: each pair once
                if (stay[3] == null && stay[4] == null && j <= p3.IndexOf(a)) continue;
                if (!a.Packed && !b.Packed) so.Add((a, b, a.Price + b.Price));
            }
        }
        var best = BestAround(p0, p1, p2, so, packedDay, used, taken, stay, limit, budget);
        if (best == null && stay[0] == null)
        {
            p0 = new List<PlannerMeal> { PackedBreakfast };
            best = BestAround(p0, p1, p2, so, packedDay, used, taken, stay, limit, budget);
        }
        // the second snack stays and nothing fits before it: it moves up
        if (best == null && stay[4] != null)
        {
            so = new List<(PlannerMeal A, PlannerMeal? B, double Price)> { (stay[4]!, null, stay[4]!.Price) };
            best = BestAround(p0, p1, p2, so, packedDay, used, taken, stay, limit, budget);
        }
        best ??= new[] { stay[0] ?? PackedBreakfast, stay[1] ?? PackedMeal, stay[2] ?? PackedMeal, stay[3] ?? PackedMeal };
        return best.Select((m, s) => new PlannerRow { Slot = Meals[s], Meal = m, Packed = m.Packed }).ToList();
    }

    private PlannerMeal[]? BestAround(List<PlannerMeal> p0, List<PlannerMeal> p1, List<PlannerMeal> p2,
        List<(PlannerMeal A, PlannerMeal? B, double Price)> snacks, bool packedDay, Dictionary<string, int> used,
        Dictionary<string, int> taken, PlannerMeal?[] stay, double limit, double budget)
    {
        var day = new PlannerMeal[5];
        PlannerMeal[]? best = null;
        var bestScore = double.NegativeInfinity;
        foreach (var breakfast in p0)
        {
            foreach (var lunch in p1)
            {
                foreach (var dinner in p2)
                {
                    var baseCost = breakfast.Price + lunch.Price + dinner.Price;
                    if (baseCost > limit) continue;
                    foreach (var sp in snacks)
                    {
                        if (baseCost + sp.Price > limit) continue;
                        day[0] = breakfast;
                        day[1] = lunch;
                        day[2] = dinner;
                        day[3] = sp.A;
                        var len = 4;
                        if (sp.B != null) day[len++] = sp.B;
                        var sc = DayEval(day, len, packedDay, used, budget);
                        if (sc > bestScore && FreeOk(day, len, taken, stay))
                        {
                            bestScore = sc;
                            best = day.Take(len).ToArray();
                        }
                    }
                }
            }
        }
        return best;
    }

    /// <summary>ComboOk for the free meals only: taken already counts the meals that stay.</summary>
    private static bool FreeOk(PlannerMeal[] day, int len, Dictionary<string, int> taken, PlannerMeal?[] stay)
    {
        var t = new Dictionary<string, int>(taken, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in stay)
        {
            if (m?.Key != null) seen.Add(m.Key);
        }
        for (var i = 0; i < len; i++)
        {
            var m = day[i];
            if (m.Key == null || stay.Contains(m)) continue;
            if (!Allowed(m, t) || !seen.Add(m.Key)) return false;
            Tally(t, m);
        }
        return true;
    }

    /// <summary>
    /// Fill the free slots of a week, Monday to Sunday. stay[day][slot] null = free. Meals that stay on later days
    /// already count for variety while the earlier days are built.
    /// </summary>
    public List<PlannerRow>[] Rebuild(PlannerMeal?[][] stay, bool[] packedDays)
    {
        var week = new List<PlannerRow>?[7];
        for (var i = 0; i < 7; i++)
        {
            week[i] = stay[i].Where(m => m != null)
                .Select(m => new PlannerRow { Meal = m!, Packed = m!.Packed }).ToList();
        }
        for (var i = 0; i < 7; i++) week[i] = FillDay(week, i, packedDays[i], stay[i]);
        return week!;
    }

    /// <summary>One day of a finished week, rebuilt around the meals that stay. oneSnack = do not add a second snack.</summary>
    public List<PlannerRow> RebuildDay(List<PlannerRow>[] week, int di, bool packedDay, PlannerMeal?[] stay, bool oneSnack = false)
    {
        return FillDay((List<PlannerRow>?[])week, di, packedDay, stay, oneSnack);
    }

    private List<PlannerRow> FillDay(List<PlannerRow>?[] week, int di, bool packedDay, PlannerMeal?[] stay, bool oneSnack = false)
    {
        var usual = !_dayBudgets.ContainsKey(di) && !_unavailable.ContainsKey(di);
        if (usual && packedDay && stay.All(m => m == null)) return BuildDay(week, di, packedDay, Budget);
        // every main slot stays (a past day): nothing to fill, and no second snack on top
        if (stay.Take(4).All(m => m != null))
        {
            return stay.Where(m => m != null)
                .Select((m, s) => new PlannerRow { Slot = Meals[s], Meal = m!, Packed = m!.Packed }).ToList();
        }
        return BuildDayAround(week, di, packedDay, stay, oneSnack);
    }

    // ---------- budget probe ----------

    private double ProbeDay(double budget)
    {
        var week = BuildWeek(AllPacked(), budget);
        double kcal = 0;
        foreach (var rows in week)
        {
            foreach (var r in rows) kcal += r.Meal.N.Kcal;
        }
        return kcal / 7 / _ref.Kcal;
    }

    /// <summary>budgetNeeded(): the daily budget (P5 steps, at most P300) that reaches 90% of the energy target, or null.</summary>
    public int? BudgetNeeded()
    {
        int lo = (int)Math.Floor(Budget / 5) + 1, hi = 60;
        _probing = true;
        try
        {
            if (lo > hi || !(ProbeDay(300) >= 0.9)) return null;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (ProbeDay(mid * 5) >= 0.9) hi = mid; else lo = mid + 1;
            }
            return lo * 5;
        }
        finally
        {
            _probing = false;
        }
    }

    // ---------- swap ----------

    /// <summary>openSwap: the three best safe meals for the slot, then the three best blocked ones with their reason.</summary>
    public List<PlannerCandidate> SwapCandidates(List<PlannerRow>[] week, int di, int slot, bool packedDay, int take = 3,
        IReadOnlyList<RankedDish>? ranked = null)
    {
        var current = week[di][slot].Meal;
        var order = Comparer<(PlannerMeal Meal, double Score)>.Create((x, y) =>
        {
            var v = y.Score - x.Score;
            if (v < 0) return -1;
            if (v > 0) return 1;
            return string.CompareOrdinal(x.Meal.Name, y.Meal.Name);
        });
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var all = SwapPool(week, di, slot, packedDay)
            .OrderBy(x => x, order)
            .Select(x => x.Meal)
            .Where(m => seen.Add(m.Key ?? m.Name))
            .ToList();
        var ok = ranked == null ? all.Where(Ok).Take(take).ToList()
            : ranked.Select(x => FindMeal(slot, x.Id, x.Cups)).Where(m => m != null && Ok(m)).Select(m => m!).Take(take).ToList();
        return ok.Concat(all.Where(m => !Ok(m)).Take(3))
            .Select(m =>
            {
                var bad = ConflictsOf(m);
                return new PlannerCandidate(m, bad.Count > 0, bad.Count > 0 ? _nutrition.AllergenReason(bad) : CompareText(current, m));
            })
            .ToList();
    }

    /// <summary>Every meal that could take the slot, with the score of the day it would make.</summary>
    private IEnumerable<(PlannerMeal Meal, double Score)> SwapPool(List<PlannerRow>[] week, int di, int slot, bool packedDay)
    {
        var rows = week[di];
        var current = rows[slot].Meal;
        var used = UsedExcept(week, di);
        double Score(PlannerMeal m)
        {
            var day = rows.Select((r, s) => s == slot ? m : r.Meal).ToArray();
            return DayEval(day, day.Length, packedDay, used, Math.Max(1, BudgetOn(di)));
        }
        return PoolFor(slot)
            .Where(m => m.Name != current.Name && !IsUnavailable(di, m.Main!.FoodId))
            .Select(m => (Meal: m, Score: Score(m)));
    }

    private static string Text(double v) => v.ToString(CultureInfo.InvariantCulture);

    private static string Fmt(double n) => ((long)JsRound(n)).ToString("#,0", CultureInfo.InvariantCulture);

    private static string Fmt1(double n) => Text(R1(n));

    private static double PctOf(double v, double reference) => JsRound(100 * v / reference);

    /// <summary>compareText(o, c): what changes against the current meal.</summary>
    public string CompareText(PlannerMeal o, PlannerMeal c)
    {
        var parts = new List<string>();
        var dp = c.Price - o.Price;
        parts.Add(dp < 0 ? "P" + Text(-dp) + " cheaper" : dp > 0 ? "P" + Text(dp) + " more" : "Same price");
        var de = JsRound(c.N.Kcal - o.N.Kcal);
        if (Math.Abs(de) >= 20) parts.Add((de > 0 ? "+" : "") + Text(de) + " kcal");
        var dq = JsRound(c.N.Protein - o.N.Protein);
        if (dq != 0) parts.Add(dq > 0 ? "+" + Text(dq) + " g protein" : Text(-dq) + " g less protein");
        var ds = JsRound((c.N.Sodium - o.N.Sodium) / 10) * 10;
        if (Math.Abs(ds) >= 50) parts.Add(ds < 0 ? Text(-ds) + " mg less sodium" : Text(ds) + " mg more sodium");
        string? bk = null;
        double bv = 0;
        foreach (var (name, diff) in new[]
        {
            ("iron", (c.N.Iron - o.N.Iron) / _ref.Iron),
            ("vitamin A", (c.N.VitA - o.N.VitA) / _ref.VitA),
            ("vitamin C", (c.N.VitC - o.N.VitC) / _ref.VitC),
        })
        {
            if (Math.Abs(diff) > Math.Abs(bv)) { bv = diff; bk = name; }
        }
        if (bk != null && Math.Abs(bv) >= 0.05) parts.Add((bv > 0 ? "more " : "less ") + bk);
        return string.Join(", ", parts);
    }

    // ---------- totals and messages ----------

    public static PlannerTotals Totals(IEnumerable<PlannerRow> rows)
    {
        var t = new PlannerTotals();
        foreach (var r in rows)
        {
            t.Price += r.Meal.Price;
            t.N.Add(r.Meal.N);
        }
        return t;
    }

    private DayIntake Intake(in PlannerTotals t) =>
        new(Kcal: t.N.Kcal, Protein: t.N.Protein, Iron: t.N.Iron, VitA: t.N.VitA, VitC: t.N.VitC, Sodium: t.N.Sodium);

    /// <summary>renderWeek, renderPackedNote, updateCover and renderBoost without the drawing.</summary>
    public PlannerSummary Summarize(List<PlannerRow>[] week, bool[] packedDays)
    {
        var s = new PlannerSummary();
        var comp = new double[5];
        var avg = new PlannerNutrients();
        var sodOver = 0;
        foreach (var rows in week)
        {
            var t = Totals(rows);
            s.Days.Add(t);
            s.WeekCost += t.Price;
            var day = Intake(t);
            s.WeekFnriSum += _nutrition.FnriScore(day, _ref);
            var f = _nutrition.FnriParts(day, _ref);
            comp[0] += f.Energy / 7;
            comp[1] += f.Protein / 7;
            comp[2] += f.Iron / 7;
            comp[3] += f.VitA / 7;
            comp[4] += f.VitC / 7;
            avg.Kcal += t.N.Kcal / 7;
            avg.Protein += t.N.Protein / 7;
            avg.Iron += t.N.Iron / 7;
            avg.VitA += t.N.VitA / 7;
            avg.VitC += t.N.VitC / 7;
            if (t.N.Sodium > _ref.SodiumLimit) sodOver += 1;
        }
        s.AvgKcal = avg.Kcal;
        s.FnriScore = (int)JsRound(s.WeekFnriSum / 7);

        var labels = new[] { "Energy", "Protein", "Iron", "Vitamin A", "Vitamin C" };
        var low = 0;
        for (var i = 1; i < 5; i++)
        {
            if (comp[i] < comp[low]) low = i;
        }
        var shown = low == 0 ? JsRound(100 * avg.Kcal / _ref.Kcal) : JsRound(comp[low]);
        s.FnriWeak = comp[low] >= 99.5 ? "Every component meets its target." : labels[low] + " is the lowest at " + Text(shown) + "% of your target.";
        if (sodOver > 0) s.FnriWeak += " Sodium is over the limit on " + Text(sodOver) + (sodOver == 1 ? " day." : " days.");

        var any = false;
        for (var di = 0; di < week.Length; di++)
        {
            for (var i = 0; i < week[di].Count; i++)
            {
                var r = week[di][i];
                if (r.Meal.Empty || (i == 0 && r.Packed && !packedDays[di])) any = true;
            }
        }
        if (any)
        {
            s.PackedNote = "Some meals are packed from home because no dish on the board fits your budget" +
                (_hidden.Count > 0 ? ", allergies and hidden dishes" : " and allergies") + ". Add your own food there to reach your calorie target.";
        }

        if (avg.Kcal / _ref.Kcal < 0.9)
        {
            var need = BudgetNeeded();
            s.CoverNote = "At P" + Text(Budget) + " a day, the board covers about " + Text(PctOf(avg.Kcal, _ref.Kcal)) + "% of your energy target. " +
                (need == null ? "More than P300 a day would be needed with the current board." : "About P" + Text(need.Value) + " a day would reach it.");
        }

        s.Boost = Boost(comp, avg);
        return s;
    }

    private PlannerBoost? Boost(double[] comp, PlannerNutrients avg)
    {
        if (_rice == null) return null;
        // protein, iron, vitamin A, vitamin C: first lowest wins
        var low = 1;
        for (var i = 2; i < 5; i++)
        {
            if (comp[i] < comp[low]) low = i;
        }
        // anemia: iron first until the week meets it
        if (_ref.Anemia && comp[2] < 99.5) low = 2;
        var key = new[] { "", "protein", "iron", "vitA", "vitC" }[low];
        var label = new[] { "", "protein", "iron", "vitamin A", "vitamin C" }[low];
        var unit = new[] { "", "g", "mg", "\u00b5g", "mg" }[low];
        double Value(in PlannerNutrients n) => low switch { 1 => n.Protein, 2 => n.Iron, 3 => n.VitA, _ => n.VitC };
        var reference = low switch { 1 => _ref.Protein, 2 => _ref.Iron, 3 => _ref.VitA, _ => _ref.VitC };
        var shownAvg = low <= 2 ? Fmt1(Value(avg)) : Fmt(Value(avg));
        var sub = "Your week averages " + shownAvg + " of " + Fmt1(reference) + " " + unit + ". These dishes on the board are rich in it.";

        var room = Budget - _rice.Price;
        var list = _dishes
            .Where(d =>
            {
                if (d.Key == PlannerDishes.PlainRice || !d.Live || IsLeftOut(d) || d.Price > room || Value(d.N) <= 0) return false;
                if (low == 3 && (Liver.Contains(d.Key.ToLowerInvariant()) || Liver.Contains(d.Name.ToLowerInvariant()))) return false;
                return Ok(MealOf(0, d));
            })
            .OrderByDescending(d => Value(d.N))
            .ThenBy(d => d.Price)
            .ThenBy(d => d.Name, StringComparer.Ordinal)
            .Take(3)
            .Select(d => MealOf(0, d))
            .ToList();
        return new PlannerBoost(key, "Boost your " + label, sub, list);
    }
}
