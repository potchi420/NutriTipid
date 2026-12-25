using System.Globalization;

namespace NutriTipid.Web.Services;

/// <summary>One weigh-in.</summary>
public record WeighIn(DateOnly Date, double Kg);

/// <summary>weightForecast() result. Status is ontrack, off, stalled, holding or drifting.</summary>
public record WeightForecast(bool Ok, string Status = "", double Weekly = 0, int Span = 0, bool Reached = false,
    double Slope = 0, DateOnly? Eta = null, int? EtaDays = null, bool Far = false);

/// <summary>planInfo() result: the calorie plan as a second forecast.</summary>
public record PlanForecast(double Rate, KcalBreakdown Parts, bool HasEta, bool Far, DateOnly? Eta, bool Steady,
    DateOnly LastDay, double LastKg, int? EtaDays);

/// <summary>chartEta() result.</summary>
public record ChartEtaResult(int Days, DateOnly Date, string Source);

/// <summary>One point of a projected path. Week is 0 for an end point between two weeks.</summary>
public record PathPoint(int Days, int Week, double Kg, DateOnly Date, bool Cross);

/// <summary>buildPath() result.</summary>
public record WeightPath(int Days, IReadOnlyList<PathPoint> Points);

/// <summary>projectPaths() result.</summary>
public record Projection(ChartEtaResult? Eta, WeightPath? Path, WeightPath? Ghost);

/// <summary>weightCall() result. Tag is null when there is only a sentence.</summary>
public record WeightCallResult(string? Tag, string Text);

/// <summary>weightNote() result. Kind is reached, fast, plateau or stale.</summary>
public record WeightNoteResult(string Kind, string Text);

/// <summary>
/// C# port of the forecast and weigh-in rules of the progress page script (Views/Progress/Index.cshtml). Pure: no
/// database and no clock (today is passed in). Each method names the JavaScript function it mirrors. Lists of
/// weigh-ins are oldest first.
/// </summary>
public class ProgressService
{
    public const double MinKg = 30;
    public const double MaxKg = 200;
    public const string RangeMessage = "Weight looks off. Use 30 to 200 kg.";
    private const int WeekCap = 84;
    private const int WeekDefault = 56;

    private readonly NutritionService _nutrition;

    public ProgressService(NutritionService nutrition)
    {
        _nutrition = nutrition;
    }

    // ---------- number and date text ----------

    /// <summary>JavaScript Math.round.</summary>
    private static double JsRound(double n) => Math.Floor(n + 0.5);

    /// <summary>Math.round(v * 10) / 10.</summary>
    public static double Round1(double v) => JsRound(v * 10) / 10;

    /// <summary>JavaScript v.toFixed(1): the exact binary value rounded, a true tie goes away from zero.</summary>
    public static string Fixed1(double v)
    {
        var a = Math.Abs(v);
        var tenths = Math.Floor(a * 10);
        // FusedMultiplyAdd rounds once, so the sign of a*10 - (tenths + 0.5) is exact
        if (Math.FusedMultiplyAdd(a, 10, -(tenths + 0.5)) >= 0) tenths += 1;
        var whole = Math.Floor(tenths / 10);
        var digit = tenths - whole * 10;
        var text = whole.ToString("F0", CultureInfo.InvariantCulture) + "." + digit.ToString("F0", CultureInfo.InvariantCulture);
        return v < 0 ? "-" + text : text;
    }

    /// <summary>String(number) for the one-decimal values the page prints.</summary>
    private static string Num(double v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>toLocaleString("en-US") for whole numbers.</summary>
    private static string Thousands(int v) => v.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>fmtDate: "Sep 29".</summary>
    public static string FmtDate(DateOnly d) => d.ToString("MMM d", CultureInfo.InvariantCulture);

    private static string Plural(int n, string word) => n.ToString(CultureInfo.InvariantCulture) + " " + word + (n == 1 ? "" : "s");

    private static int DaysBetween(DateOnly from, DateOnly to) => to.DayNumber - from.DayNumber;

    // ---------- forecast ----------

    /// <summary>Mirrors goalReached(kg, goal, targetKg).</summary>
    public static bool GoalReached(double kg, string goal, double targetKg)
    {
        return (goal == "lose" && kg <= targetKg) || (goal == "gain" && kg >= targetKg);
    }

    /// <summary>Mirrors weightForecast(rows, goal, targetKg): least squares over the last 42 days, 3+ entries over 7+ days.</summary>
    public WeightForecast Forecast(IReadOnlyList<WeighIn> rows, string goal, double targetKg)
    {
        var none = new WeightForecast(false);
        if (rows.Count == 0) return none;
        var last = rows[rows.Count - 1];
        var win = rows.Where(r => DaysBetween(r.Date, last.Date) <= 42).ToList();
        if (win.Count < 3) return none;
        var first = win[0].Date;
        var span = DaysBetween(first, last.Date);
        if (span < 7) return none;
        var n = win.Count;
        double mx = 0, my = 0;
        foreach (var r in win)
        {
            mx += DaysBetween(first, r.Date);
            my += r.Kg;
        }
        mx /= n;
        my /= n;
        double num = 0, den = 0;
        foreach (var r in win)
        {
            var x = DaysBetween(first, r.Date);
            num += (x - mx) * (r.Kg - my);
            den += (x - mx) * (x - mx);
        }
        if (!(den > 0)) return none;
        var slope = num / den;
        if (!double.IsFinite(slope)) return none;
        var weekly = slope * 7;
        var lastKg = last.Kg;
        string status;
        if (goal == "hold")
        {
            status = Math.Abs(weekly) < 0.25 ? "holding" : "drifting";
        }
        else
        {
            var toward = goal == "lose" ? -weekly : weekly;
            status = toward >= 0.1 ? "ontrack" : toward <= -0.1 ? "off" : "stalled";
        }
        var reached = GoalReached(lastKg, goal, targetKg);
        int? etaDays = null;
        var far = false;
        DateOnly? eta = null;
        if (status == "ontrack" && !reached)
        {
            var d = (targetKg - lastKg) / slope;
            if (d > 364) far = true;
            else
            {
                etaDays = (int)Math.Max(1, Math.Ceiling(d));
                eta = last.Date.AddDays(etaDays.Value);
            }
        }
        return new WeightForecast(true, status, weekly, span, reached, slope, eta, etaDays, far);
    }

    /// <summary>Mirrors planInfo(rows, goal, targetKg). Null without a usable profile.</summary>
    public PlanForecast? PlanInfo(ProfileInput? profile, IReadOnlyList<WeighIn> rows, string goal, double targetKg)
    {
        if (profile == null || rows.Count == 0) return null;
        var last = rows[rows.Count - 1];
        var cp = profile with { Weight = last.Kg, TargetKg = targetKg, Goal = goal };
        var parts = _nutrition.KcalParts(cp);
        if (!parts.Has) return null;
        var rate = _nutrition.PlanRate(cp);
        var eta = _nutrition.PlanEta(cp, last.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        DateOnly? date = null;
        if (eta != null) date = DateOnly.ParseExact(eta.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        int? etaDays = eta != null && !eta.Far ? Math.Max(1, DaysBetween(last.Date, date!.Value)) : null;
        return new PlanForecast(rate, parts, eta != null, eta != null && eta.Far, date,
            goal == "hold" || Math.Abs(rate) < 0.05, last.Date, last.Kg, etaDays);
    }

    /// <summary>Mirrors chartEta(fc, plan).</summary>
    public static ChartEtaResult? ChartEta(WeightForecast fc, PlanForecast? plan)
    {
        if (fc.Ok && fc.Status == "ontrack" && fc.EtaDays != null)
        {
            return new ChartEtaResult(fc.EtaDays.Value, fc.Eta!.Value, "trend");
        }
        if (plan != null && plan.EtaDays != null) return new ChartEtaResult(plan.EtaDays.Value, plan.Eta!.Value, "plan");
        return null;
    }

    /// <summary>Mirrors buildPath(startDay, startKg, perDay, days, crossKg).</summary>
    public static WeightPath? BuildPath(DateOnly start, double startKg, double perDay, int days, double? crossKg)
    {
        double whole = days;
        var endKg = startKg + perDay * days;
        if (endKg < 25 || endKg > 220)
        {
            whole = Math.Floor(((endKg < 25 ? 25 : 220) - startKg) / perDay);
            crossKg = null;
        }
        if (!(whole >= 1)) return null;
        var total = (int)whole;
        var marks = new List<(int Days, int Week)>();
        for (var d = 7; d <= total; d += 7) marks.Add((d, d / 7));
        if (marks.Count == 0 || marks[marks.Count - 1].Days != total) marks.Add((total, 0));
        var pts = marks
            .Select(m => new PathPoint(m.Days, m.Week, Round1(startKg + perDay * m.Days), start.AddDays(m.Days), false))
            .ToList();
        if (crossKg != null)
        {
            pts[pts.Count - 1] = pts[pts.Count - 1] with { Kg = Round1(crossKg.Value), Cross = true };
        }
        return new WeightPath(total, pts);
    }

    /// <summary>Mirrors projectPaths(): the forecast path (weekly, at most 84 days, 56 without a target date) and the plan's.</summary>
    public Projection Project(IReadOnlyList<WeighIn> rows, WeightForecast fc, string goal, double targetKg, PlanForecast? plan)
    {
        if (rows.Count == 0) return new Projection(null, null, null);
        var last = rows[rows.Count - 1];
        var reached = GoalReached(last.Kg, goal, targetKg);
        var eta = ChartEta(fc, plan);
        var span = eta != null ? Math.Min(eta.Days, WeekCap) : WeekDefault;
        WeightPath? path = null, ghost = null;
        if (fc.Ok)
        {
            path = BuildPath(last.Date, last.Kg, fc.Slope, span,
                eta != null && eta.Source == "trend" && eta.Days <= WeekCap ? targetKg : null);
            if (path != null && plan != null && !reached)
            {
                var cross = plan.EtaDays != null && plan.EtaDays <= path.Days;
                ghost = BuildPath(last.Date, last.Kg, plan.Rate / 7, cross ? plan.EtaDays!.Value : path.Days, cross ? targetKg : null);
            }
        }
        else if (plan != null && !reached)
        {
            path = BuildPath(last.Date, last.Kg, plan.Rate / 7, span, eta != null && eta.Days <= WeekCap ? targetKg : null);
        }
        return new Projection(eta, path, ghost);
    }

    // ---------- sentences ----------

    private static string SignedKg(double v) => (v < 0 ? "-" : "+") + Fixed1(Math.Abs(v)) + "kg";

    private static string PlanWho(PlanForecast plan)
    {
        return Thousands(plan.Parts.Target) + " kcal against " + Thousands(plan.Parts.Tdee) + " burned: ";
    }

    private static string PlanText(PlanForecast plan, string goal, string t)
    {
        if (plan.Steady) return PlanWho(plan) + "holding steady.";
        var w = Fixed1(Math.Abs(plan.Rate));
        var pace = goal == "gain" ? "gaining about " + w + "kg a week" : "about " + w + "kg a week";
        if (plan.Far) return PlanWho(plan) + pace + ", more than a year at this pace.";
        if (!plan.HasEta) return PlanWho(plan) + pace + ", which does not reach your " + t + "kg target.";
        var label = FmtDate(plan.Eta!.Value);
        if (plan.EtaDays > WeekCap)
        {
            return PlanWho(plan) + pace + ", reaching " + t + "kg around " + label + ", past the end of this chart.";
        }
        return PlanWho(plan) + pace + ", target around " + label + ".";
    }

    /// <summary>Mirrors plateauApplies(rows, goal): under 0.2kg of movement in 14 days on a lose or gain goal.</summary>
    public static bool PlateauApplies(IReadOnlyList<WeighIn> rows, string goal)
    {
        if (goal == "hold" || rows.Count == 0) return false;
        var last = rows[rows.Count - 1].Date;
        var recent = rows.Where(r => DaysBetween(r.Date, last) <= 14).Select(r => r.Kg).ToList();
        return recent.Count >= 2 && Round1(recent.Max() - recent.Min()) < 0.2;
    }

    /// <summary>Mirrors pairRate(rows): kg a week from the last two weigh-ins when 3+ days apart.</summary>
    public static double? PairRate(IReadOnlyList<WeighIn> rows)
    {
        if (rows.Count < 2) return null;
        var a = rows[rows.Count - 2];
        var b = rows[rows.Count - 1];
        var d = DaysBetween(a.Date, b.Date);
        return d >= 3 ? (b.Kg - a.Kg) / d * 7 : null;
    }

    /// <summary>Mirrors weightCall(rows, fc, goal, targetKg, plan). Null with no weigh-ins.</summary>
    public WeightCallResult? Call(IReadOnlyList<WeighIn> rows, WeightForecast fc, string goal, double targetKg, PlanForecast? plan)
    {
        if (rows.Count == 0) return null;
        var last = rows[rows.Count - 1];
        var t = Num(Round1(targetKg));
        if (GoalReached(last.Kg, goal, targetKg))
        {
            return new WeightCallResult("Goal reached", "At " + Fixed1(last.Kg) + "kg, past your " + t + "kg target.");
        }
        var planClause = plan != null
            ? (plan.Steady ? "your plan expects steady weight" : "your plan expects " + SignedKg(plan.Rate) + " a week")
            : "";
        if (PlateauApplies(rows, goal))
        {
            return new WeightCallResult("Stalled", "No change in 2 weeks." +
                (plan != null ? " " + char.ToUpperInvariant(planClause[0]) + planClause.Substring(1) + "." : ""));
        }
        if (!fc.Ok)
        {
            if (plan != null) return new WeightCallResult("Plan estimate", PlanText(plan, goal, t));
            return new WeightCallResult(null, "Add weigh-ins over at least a week to see where your trend is heading.");
        }
        var w = Fixed1(Math.Abs(fc.Weekly));
        var dir = fc.Weekly < 0 ? "Down" : "Up";
        var cmp = plan != null ? "Your weigh-ins show " + SignedKg(fc.Weekly) + " a week; " + planClause + ". " : "";
        var label = fc.Eta != null ? FmtDate(fc.Eta.Value) : "";
        var past = fc.EtaDays > WeekCap;
        if (fc.Status == "ontrack")
        {
            string text;
            if (plan != null)
            {
                text = cmp + (fc.Far ? "Reaching " + t + "kg is more than a year away at this pace."
                    : past ? "Reaching " + t + "kg around " + label + ", past the end of this chart."
                    : "Target around " + label + ".");
            }
            else
            {
                text = "About " + w + "kg a week. " +
                    (fc.Far ? "Reaching " + t + "kg is more than a year away at this pace."
                        : "At this pace you reach " + t + "kg around " + label + (past ? ", past the end of this chart." : "."));
            }
            return new WeightCallResult("On track", text);
        }
        if (fc.Status == "off")
        {
            return new WeightCallResult("Off track",
                cmp + dir + " " + (plan != null ? "" : "about ") + w + "kg a week, away from your " + t + "kg target.");
        }
        if (fc.Status == "stalled")
        {
            return new WeightCallResult("Stalled",
                cmp + "Little change in the last " + Plural((int)Math.Max(1, JsRound(fc.Span / 7.0)), "week") + ".");
        }
        if (fc.Status == "holding")
        {
            return new WeightCallResult("Holding", cmp + "Holding near " + Fixed1(last.Kg) + "kg.");
        }
        return new WeightCallResult("Drifting",
            cmp + (dir == "Up" ? "Drifting up about " + w + "kg a week." : "Drifting down about " + w + "kg a week."));
    }

    /// <summary>Mirrors weightNote(rows, fc, goal, targetKg, todayIso): one note at a time, in priority order.</summary>
    public WeightNoteResult? Note(IReadOnlyList<WeighIn> rows, WeightForecast fc, string goal, double targetKg, DateOnly today)
    {
        if (rows.Count == 0) return null;
        var last = rows[rows.Count - 1];
        if (GoalReached(last.Kg, goal, targetKg))
        {
            return new WeightNoteResult("reached", "Target reached. Switch your goal to Hold to keep it there.");
        }
        var pr = PairRate(rows);
        if ((fc.Ok && Math.Abs(fc.Weekly) > 1) || (pr != null && Math.Abs(pr.Value) > 1))
        {
            return new WeightNoteResult("fast", "Faster than the recommended 0.5 to 1kg a week. Talk to the PCU University Clinic.");
        }
        if (PlateauApplies(rows, goal))
        {
            return new WeightNoteResult("plateau", "No change for 2 weeks. Check your logged intake against your calorie target.");
        }
        var age = DaysBetween(last.Date, today);
        if (age > 10)
        {
            return new WeightNoteResult("stale", "Last weigh-in was " + age.ToString(CultureInfo.InvariantCulture) +
                " days ago. The forecast gets less reliable without new entries.");
        }
        return null;
    }

    // ---------- logging a weigh-in ----------

    /// <summary>weekState(): the latest entry is replaced while it is 6 days old or less.</summary>
    public static bool IsUpdate(IReadOnlyList<WeighIn> rows, DateOnly today)
    {
        return rows.Count > 0 && DaysBetween(rows[rows.Count - 1].Date, today) <= 6;
    }

    /// <summary>jumpFrom(): kg between the new weight and the entry before the one being written.</summary>
    public static double Jump(IReadOnlyList<WeighIn> rows, DateOnly today, double kg)
    {
        var index = IsUpdate(rows, today) ? rows.Count - 2 : rows.Count - 1;
        return index < 0 ? 0 : Round1(Math.Abs(kg - rows[index].Kg));
    }

    public static string JumpMessage(double jump) => "That is " + Fixed1(jump) + "kg from your last weigh-in.";

    /// <summary>What a weigh-in changed, for the message under the form.</summary>
    public static string TargetMessage(string goal, string? oldGoal, int kcal, double targetKg)
    {
        var target = kcal.ToString("#,0", CultureInfo.InvariantCulture) + " kcal a day";
        var plan = " The rest of your plan follows it.";
        if (goal == oldGoal) return "Your calorie target is now " + target + "." + plan;
        var t = Fixed1(targetKg) + "kg";
        var what = goal == "hold" ? "You reached your " + t + " target, so your plan now keeps you there: "
            : goal == "gain" ? "You are below the weight to keep, so your plan now adds calories: "
            : "You are above your " + t + " target, so your plan now cuts calories: ";
        return what + target + "." + plan;
    }

    public static string SavedMessage(bool updating, DateOnly date)
    {
        return (updating ? "Entry updated for " : "Entry saved for ") + FmtDate(date) + ".";
    }
}
