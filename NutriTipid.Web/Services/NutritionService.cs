using System.Globalization;
using System.Text.RegularExpressions;

namespace NutriTipid.Web.Services;

/// <summary>
/// The profile as profile.js reads it (the "nutritipid-profile" localStorage object), metric units.
/// Numbers default to NaN, which is what Number(undefined) gives in JavaScript, so a missing field
/// fails the same "greater than 0" checks. Activity is the multiplier text ("1.375") exactly as the browser stores it.
/// </summary>
public record ProfileInput(
    double Age = double.NaN,
    string? Sex = null,
    double Weight = double.NaN,
    double Height = double.NaN,
    string? Activity = null,
    string? Goal = null,
    double TargetKg = double.NaN,
    IReadOnlyList<string?>? Conditions = null,
    IReadOnlyList<string?>? Allergies = null);

/// <summary>One day of intake for the FNRI proxy. Unset values count as 0, like Number(v) || 0.</summary>
public record DayIntake(double Kcal = 0, double Protein = 0, double Iron = 0, double VitA = 0, double VitC = 0, double Sodium = 0);

/// <summary>kcalParts() result.</summary>
public record KcalBreakdown(int Bmr, int Tdee, int Target, int Deficit, bool Has);

/// <summary>healthyRange() result.</summary>
public record KgRange(double MinKg, double MaxKg);

/// <summary>planEta() result. Date is yyyy-MM-dd.</summary>
public record PlanEtaResult(string Date, double Weeks, bool Far);

/// <summary>One AMDR band in percent of energy.</summary>
public record AmdrRange(double Min, double Max);

/// <summary>pdri().amdr.</summary>
public record AmdrRanges(AmdrRange Protein, AmdrRange Fat, AmdrRange Carb);

/// <summary>pdri() result. Anemia makes the planner weigh iron higher.</summary>
public record PdriRefs(int Kcal, double Protein, double VitA, double VitC, double Iron, AmdrRanges Amdr, double SodiumLimit, bool Hypertension,
    bool Anemia = false);

/// <summary>fnriParts() result, each 0 to 100.</summary>
public record FnriBreakdown(double Energy, double Protein, double Iron, double VitA, double VitC);

/// <summary>referralParts() result: lower-cased conditions and "", "underweight" or "obese".</summary>
public record ReferralBreakdown(IReadOnlyList<string> Conditions, string Bmi);

/// <summary>
/// Server-side port of wwwroot/assets/js/profile.js. Pure functions, no database, no clock except planEta
/// when no start date is given. Each method names the JavaScript function it mirrors.
/// JavaScript functions that read localStorage (readProfile, allergies) take the data as a parameter here.
/// </summary>
public class NutritionService
{
    /// <summary>profile.js KCAL_PER_KG, a rule-of-thumb approximation.</summary>
    private const double KcalPerKg = 7700;

    private static readonly string[] AllergenGroupList = { "Shellfish", "Fish", "Egg", "Milk", "Peanut", "Wheat", "Soy" };

    private static readonly IReadOnlyDictionary<string, string> AllergenHintMap = new Dictionary<string, string>
    {
        ["Shellfish"] = "shrimp (hipon), crab, squid, mussels (tahong), bagoong alamang, oyster sauce",
        ["Fish"] = "fish, patis (fish sauce), bagoong isda, dilis",
        ["Egg"] = "chicken egg, quail egg (itlog pugo), salted egg",
        ["Milk"] = "milk, cheese, butter, evaporated or condensed milk",
        ["Peanut"] = "peanuts, peanut sauce (kare-kare), peanut butter",
        ["Wheat"] = "bread, pancit canton/miki, breading, flour, toyo",
        ["Soy"] = "toyo (soy sauce), tokwa, taho, tausi",
    };

    private static readonly Regex FloatPrefix = new(@"^\s*[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?", RegexOptions.Compiled);

    // ---------- helpers ----------

    /// <summary>JavaScript Math.round: halves go toward positive infinity (C# Math.Round goes to even).</summary>
    private static double JsRound(double n)
    {
        return Math.Floor(n + 0.5);
    }

    /// <summary>profile.js round1: round to 0.1.</summary>
    private static double Round1(double n)
    {
        return JsRound(n * 10) / 10;
    }

    /// <summary>JavaScript parseFloat: the leading number of the text, NaN when there is none.</summary>
    public static double ParseFloat(string? text)
    {
        if (text == null) return double.NaN;
        var m = FloatPrefix.Match(text);
        if (!m.Success) return double.NaN;
        return double.TryParse(m.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;
    }

    private static bool HasCondition(ProfileInput p, string name)
    {
        return p.Conditions != null && p.Conditions.Any(c => (c ?? "null").Trim().ToLowerInvariant() == name);
    }

    // ---------- health rule ----------

    /// <summary>Conditions that need a diet from a professional (BLOCK_GOAL_CHANGE), in the order they are named to the student.</summary>
    private static readonly string[] Therapeutic = { "Diabetes", "Kidney disease", "Heart disease", "Fatty liver", "Another serious illness" };
    private const string Anemia = "anemia";

    /// <summary>True when the BMI is under 18.5 (WHO), false without a usable weight and height.</summary>
    private static bool Underweight(ProfileInput p)
    {
        return p.Weight > 0 && p.Height > 0 && p.Weight / Math.Pow(p.Height / 100, 2) < 18.5;
    }

    /// <summary>
    /// Mirrors healthGoal(src, goal), the goal the calorie target may use. Diabetes and the other therapeutic
    /// conditions block both a cut and a surplus.
    /// Anemia blocks a cut, and a surplus unless the student is underweight. Underweight always gains. These follow
    /// HealthCondition.SolverAction (BLOCK_GOAL_CHANGE, MAINTAIN_IRON_BOOST); hypertension only changes the sodium limit.
    /// </summary>
    public string? HealthGoal(ProfileInput p, string? goal)
    {
        if (Therapeutic.Any(c => HasCondition(p, c.ToLowerInvariant()))) return "hold";
        if (Underweight(p)) return "gain";
        if (HasCondition(p, Anemia)) return "hold";
        return goal;
    }

    /// <summary>Mirrors healthHold(src): the condition that keeps the calories at maintenance, "" when none does.</summary>
    public string HealthHold(ProfileInput? src)
    {
        if (src == null) return string.Empty;
        var name = Therapeutic.FirstOrDefault(c => HasCondition(src, c.ToLowerInvariant()));
        if (name != null) return name;
        return HasCondition(src, Anemia) && !Underweight(src) ? "Anemia" : string.Empty;
    }

    /// <summary>
    /// The goal after a new weigh-in. A cut or a gain ends when the target is reached. A hold only turns back into a
    /// cut or a gain when the weight is more than 2 kg off the target, so normal day to day changes do not flip it.
    /// </summary>
    public string NextGoal(ProfileInput p)
    {
        var goal = p.Goal ?? "hold";
        if (p.Weight > 0 && p.TargetKg > 0)
        {
            var off = Round1(p.Weight - p.TargetKg);
            if (goal == "lose" && off <= 0) goal = "hold";
            else if (goal == "gain" && off >= 0) goal = "hold";
            else if (goal == "hold" && off > 2) goal = "lose";
            else if (goal == "hold" && off < -2) goal = "gain";
        }
        return HealthGoal(p, goal) ?? "hold";
    }

    /// <summary>JavaScript Number(v) || 0 for a number.</summary>
    private static double Num0(double v)
    {
        return double.IsNaN(v) ? 0 : v;
    }

    // ---------- calories ----------

    /// <summary>Mirrors kcalParts(src). Mifflin-St Jeor BMR x activity, goal step of 300, rounded to 50, clamped 1200 to 2500.
    /// No profile (null) or unusable numbers gives the 1,500 default with Has = false.</summary>
    public KcalBreakdown KcalParts(ProfileInput? src)
    {
        var empty = new KcalBreakdown(0, 0, 1500, 0, false);
        if (src == null) return empty;
        var w = src.Weight;
        var h = src.Height;
        var a = src.Age;
        if (!(w > 0) || !(h > 0) || !(a > 0)) return empty;
        var sex = src.Sex;
        var goal = src.Goal;
        if (string.IsNullOrEmpty(goal) && src.TargetKg > 0) goal = GoalFromTarget(w, src.TargetKg);
        goal = HealthGoal(src, goal);
        var bmr = 10 * w + 6.25 * h - 5 * a + (sex == "M" ? 5 : sex == "F" ? -161 : -78);
        var factor = ParseFloat(src.Activity);
        if (double.IsNaN(factor) || factor == 0) factor = 12 / 10.0;
        var tdee = bmr * factor;
        var target = goal == "gain" ? tdee + 300 : goal == "hold" ? tdee : tdee - 300;
        target = JsRound(target / 50) * 50;
        if (target < 1200) target = 1200;
        if (target > 2500) target = 2500;
        var tdeeRounded = (int)JsRound(tdee);
        var targetInt = (int)target;
        return new KcalBreakdown((int)JsRound(bmr), tdeeRounded, targetInt, tdeeRounded - targetInt, true);
    }

    /// <summary>Mirrors kcalTarget(src).</summary>
    public int KcalTarget(ProfileInput? src)
    {
        return KcalParts(src).Target;
    }

    // ---------- weight range and goal ----------

    /// <summary>Mirrors healthyRange(heightCm). BMI 18.5 to 24.9 as kg, rounded to 0.1.</summary>
    public KgRange HealthyRange(double heightCm)
    {
        var m = heightCm / 100;
        return new KgRange(Round1(18.5 * m * m), Round1(24.9 * m * m));
    }

    /// <summary>Mirrors suggestTarget(weightKg, heightCm). Nearest healthy weight, rounded toward the healthy side.</summary>
    public double SuggestTarget(double weightKg, double heightCm)
    {
        var w = weightKg;
        var m = heightCm / 100;
        var r = HealthyRange(heightCm);
        if (w > r.MaxKg) return Math.Floor(24.9 * m * m * 10 + 1e-9) / 10;
        if (w < r.MinKg) return Math.Ceiling(18.5 * m * m * 10 - 1e-9) / 10;
        return Round1(w);
    }

    /// <summary>Mirrors goalFromTarget(weightKg, targetKg): "lose", "gain" or "hold" with a 0.5 kg dead band.</summary>
    public string GoalFromTarget(double weightKg, double targetKg)
    {
        if (targetKg < weightKg - 0.5) return "lose";
        if (targetKg > weightKg + 0.5) return "gain";
        return "hold";
    }

    /// <summary>Mirrors planRate(src). kg per week the plan implies, negative = losing.</summary>
    public double PlanRate(ProfileInput? src)
    {
        var k = KcalParts(src);
        return (-(double)k.Deficit) * 7 / KcalPerKg;
    }

    /// <summary>Mirrors planEta(src, fromIso). Null for hold, no pace, or a pace that moves away from the target.
    /// fromIso is yyyy-MM-dd; null or empty means today (server local date, like new Date()).</summary>
    public PlanEtaResult? PlanEta(ProfileInput? src, string? fromIso = null)
    {
        if (src == null) return null;
        var w = src.Weight;
        var t = src.TargetKg;
        if (!(w > 0) || !(t > 0)) return null;
        if (GoalFromTarget(w, t) == "hold") return null;
        var rate = PlanRate(src);
        if (Math.Abs(rate) < 0.02 || (t - w) * rate <= 0) return null;
        var weeks = (t - w) / rate;
        DateOnly d;
        if (!string.IsNullOrEmpty(fromIso))
        {
            if (!DateOnly.TryParseExact(fromIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null;
        }
        else
        {
            d = DateOnly.FromDateTime(DateTime.Now);
        }
        try
        {
            d = d.AddDays((int)Math.Ceiling(weeks * 7));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
        return new PlanEtaResult(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), JsRound(weeks * 10) / 10, weeks > 52);
    }

    // ---------- allergens ----------

    /// <summary>Mirrors window.NutriTipid.allergenGroups, the seven general groups in display order.</summary>
    public IReadOnlyList<string> AllergenGroups => AllergenGroupList;

    /// <summary>Mirrors window.NutriTipid.allergenHints.</summary>
    public IReadOnlyDictionary<string, string> AllergenHints => AllergenHintMap;

    /// <summary>Mirrors normalizeAllergens(list). "None" and unknown values are dropped, "Shrimp" becomes Shellfish, matching is
    /// case-insensitive, no duplicates. extraKnown stands in for the admin-added lookups in localStorage "nutritipid-allergens"
    /// (the server passes the Allergy table names).</summary>
    public List<string> NormalizeAllergens(IEnumerable<string?>? list, IEnumerable<string?>? extraKnown = null)
    {
        var known = new List<string>(AllergenGroupList);
        if (extraKnown != null)
        {
            foreach (var a in extraKnown)
            {
                if (a == null) continue;
                var s = a.Trim();
                if (s.Length > 0 && !known.Contains(s)) known.Add(s);
            }
        }
        var res = new List<string>();
        if (list == null) return res;
        foreach (var v in list)
        {
            if (v == null) continue;
            var t = v.Trim();
            if (t.Length == 0 || t.ToLowerInvariant() == "none") continue;
            if (t.ToLowerInvariant() == "shrimp") t = "Shellfish";
            string? hit = null;
            foreach (var k in known)
            {
                if (k.ToLowerInvariant() == t.ToLowerInvariant()) hit = k;
            }
            if (hit != null && !res.Contains(hit)) res.Add(hit);
        }
        return res;
    }

    /// <summary>Mirrors allergies(). The profile's allergy list in effect; the caller passes the saved list instead of localStorage.</summary>
    public List<string> Allergies(IEnumerable<string?>? profileAllergies, IEnumerable<string?>? extraKnown = null)
    {
        return NormalizeAllergens(profileAllergies, extraKnown);
    }

    /// <summary>Mirrors allergenConflicts(dishAllergens). The user's groups that a dish carries; the user's list is passed in.</summary>
    public List<string> AllergenConflicts(IEnumerable<string?>? profileAllergies, IEnumerable<string?>? dishAllergens, IEnumerable<string?>? extraKnown = null)
    {
        var mine = Allergies(profileAllergies, extraKnown);
        if (mine.Count == 0) return new List<string>();
        var has = NormalizeAllergens(dishAllergens, extraKnown);
        return mine.Where(a => has.Contains(a)).ToList();
    }

    /// <summary>Mirrors allergenReason(conflicts). One line for a blocked dish, "" when nothing conflicts.</summary>
    public string AllergenReason(IReadOnlyList<string>? conflicts)
    {
        if (conflicts == null || conflicts.Count == 0) return string.Empty;
        return "Contains " + string.Join(", ", conflicts) + ", on your allergy list.";
    }

    // ---------- FNRI references and score ----------

    /// <summary>Mirrors pdri(src). FNRI PDRI 2015 daily references; null src reads as the no-profile defaults.</summary>
    public PdriRefs Pdri(ProfileInput? src)
    {
        var p = src ?? new ProfileInput();
        var age = p.Age;
        var adult = !(age > 0) || age >= 19;
        var sex = p.Sex == "M" || p.Sex == "F" ? p.Sex : null;
        double Pick(double m, double f) => sex == "M" ? m : sex == "F" ? f : Math.Max(m, f);
        double iron;
        if (!adult) iron = Pick(14, 28);
        else if (age >= 50) iron = Pick(12, 10);
        else iron = Pick(12, 28);
        var htn = p.Conditions != null && p.Conditions.Any(c => (c ?? "null").ToLowerInvariant() == "hypertension");
        return new PdriRefs(
            KcalParts(p).Target,
            adult ? Pick(71, 62) : Pick(72, 61),
            adult ? Pick(700, 600) : Pick(800, 600),
            Pick(70, 60),
            iron,
            adult
                ? new AmdrRanges(new AmdrRange(10, 15), new AmdrRange(15, 30), new AmdrRange(55, 75))
                : new AmdrRanges(new AmdrRange(6, 15), new AmdrRange(15, 30), new AmdrRange(55, 79)),
            htn ? 1500 : 2000,
            htn,
            HasCondition(p, Anemia));
    }

    /// <summary>Mirrors fnriParts(day, refs). Each part 0 to 100; energy is 100 within 90 to 110% of target.</summary>
    public FnriBreakdown FnriParts(DayIntake? day, PdriRefs? refs = null)
    {
        var r = refs ?? Pdri(null);
        var d = day ?? new DayIntake();
        double Pct(double v, double reference) => Math.Min(100, 100 * Num0(v) / reference);
        var ratio = Num0(d.Kcal) / r.Kcal;
        var kcalPts = (0.9 <= ratio && 1.1 >= ratio) ? 100 : Math.Max(0, 100 - Math.Abs(ratio - 1) * 200);
        return new FnriBreakdown(kcalPts, Pct(d.Protein, r.Protein), Pct(d.Iron, r.Iron), Pct(d.VitA, r.VitA), Pct(d.VitC, r.VitC));
    }

    /// <summary>Mirrors fnriScore(day, refs). The five parts averaged, sodium over the limit takes 1 point per 10 mg (max 30), rounded to 0.1.</summary>
    public double FnriScore(DayIntake? day, PdriRefs? refs = null)
    {
        var r = refs ?? Pdri(null);
        var d = day ?? new DayIntake();
        var f = FnriParts(d, r);
        var score = (0 + f.Energy + f.Protein + f.Iron + f.VitA + f.VitC) / 5;
        var sod = Num0(d.Sodium);
        var lim = r.SodiumLimit;
        if (sod > lim) score = Math.Max(0, score - Math.Min(30, (sod - lim) / 10));
        return JsRound(score * 10) / 10;
    }

    // ---------- referral ----------

    /// <summary>Mirrors referralParts(src). Saved conditions lower-cased ("None" never counts) and the WHO BMI band when
    /// weight is 30 to 200 kg and height 130 to 220 cm.</summary>
    public ReferralBreakdown ReferralParts(ProfileInput? src)
    {
        var conditions = new List<string>();
        var bmiBand = string.Empty;
        if (src == null) return new ReferralBreakdown(conditions, bmiBand);
        if (src.Conditions != null)
        {
            foreach (var c in src.Conditions)
            {
                var t = c == null ? string.Empty : c.Trim().ToLowerInvariant();
                if (t.Length > 0 && t != "none" && !conditions.Contains(t)) conditions.Add(t);
            }
        }
        var w = src.Weight;
        var h = src.Height;
        if (w >= 30 && w <= 200 && h >= 130 && h <= 220)
        {
            var bmi = w / Math.Pow(h / 100, 2);
            if (bmi < 18.5) bmiBand = "underweight";
            else if (bmi >= 30) bmiBand = "obese";
        }
        return new ReferralBreakdown(conditions, bmiBand);
    }

    /// <summary>Mirrors referral(src). Reasons to see a professional, empty = none.</summary>
    public List<string> Referral(ProfileInput? src)
    {
        var parts = ReferralParts(src);
        var output = new List<string>(parts.Conditions);
        if (parts.Bmi == "underweight") output.Add("an underweight BMI");
        else if (parts.Bmi == "obese") output.Add("a BMI in the obese range");
        return output;
    }

    /// <summary>Mirrors referralText(src). The one shared referral message, "" when there is no reason to refer.</summary>
    public string ReferralText(ProfileInput? src)
    {
        var parts = ReferralParts(src);
        const string ask = "Please consult the PCU University Clinic or your doctor before changing your diet.";
        const string general = "NutriTipid gives general meal planning only and does not replace medical advice.";
        var con = parts.Conditions.Count > 0 ? JoinReasons(parts.Conditions) : string.Empty;
        if (con.Length > 0 && parts.Bmi.Length > 0) return "You listed " + con + ", and your BMI is in the " + parts.Bmi + " range. " + general + " " + ask;
        if (con.Length > 0) return "You listed " + con + ". " + general + " " + ask;
        if (parts.Bmi.Length > 0) return "Your BMI is in the " + parts.Bmi + " range. " + ask;
        return string.Empty;
    }

    /// <summary>Mirrors joinReasons(list): "a", "a and b", "a, b and c".</summary>
    public string JoinReasons(IReadOnlyList<string> list)
    {
        if (list.Count < 2) return string.Concat(list);
        return string.Join(", ", list.Take(list.Count - 1)) + " and " + list[list.Count - 1];
    }
}
