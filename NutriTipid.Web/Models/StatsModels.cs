using System.Text.Json.Serialization;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Models;

// The computed figures as the dashboard, progress page and assistant read them. Property names go out camelCased.

/// <summary>The current week of one student: day by day, the week so far, the last four weeks.</summary>
public class StatsDto
{
    public string Today { get; set; } = string.Empty;
    public string WeekStart { get; set; } = string.Empty;
    /// <summary>The day the first meal plan was made, null without one.</summary>
    public string? FirstPlanDate { get; set; }
    public bool HasProfile { get; set; }
    /// <summary>A plan for this week is stored.</summary>
    public bool HasPlan { get; set; }
    public double Budget { get; set; }
    /// <summary>0 without a profile.</summary>
    public int KcalTarget { get; set; }
    /// <summary>Daily protein from the PDRI, 0 without a profile.</summary>
    public double ProteinTarget { get; set; }
    public List<StatsDayDto> Days { get; set; } = new();
    public WeekStats Week { get; set; } = null!;
    /// <summary>Oldest first, the current week last.</summary>
    public List<TrendWeekDto> Trend { get; set; } = new();
    public string SwapLine { get; set; } = string.Empty;
    public string MicroNote { get; set; } = string.Empty;
    public string BalanceNote { get; set; } = string.Empty;
    public string MissingNote { get; set; } = StatsRules.MissingNote;
}

public class StatsDayDto
{
    public string Date { get; set; } = string.Empty;
    public bool Future { get; set; }
    /// <summary>True when the day's planned meals can be ticked (not in the future, not before the first plan).</summary>
    public bool CanConfirm { get; set; }
    /// <summary>The day's eaten totals.</summary>
    public DayStats Eaten { get; set; } = null!;
    public List<PlanMealDto> Meals { get; set; } = new();
    /// <summary>Planned meals plus added servings, in pesos. Not the same as what was eaten.</summary>
    public double PlannedSpend { get; set; }
    /// <summary>The day's pesos: the usual budget, or its own when the student had less that day.</summary>
    public double Budget { get; set; }
}

/// <summary>One planned meal. A confirmed one shows what was recorded, even if the plan changed since.</summary>
public class PlanMealDto
{
    public int Slot { get; set; }
    public bool Confirmed { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Price { get; set; }
    public int Kcal { get; set; }
    /// <summary>Eaten from home: no peso cost, calories estimated for breakfast and unknown otherwise.</summary>
    public bool FromHome { get; set; }
    public string Dot { get; set; } = string.Empty;
    public string C { get; set; } = string.Empty;
    public string? Ink { get; set; }
    /// <summary>The detail rows a confirmation records. Empty for a meal from home.</summary>
    [JsonIgnore]
    public List<DetailRow> Parts { get; set; } = new();
}

public class TrendWeekDto
{
    public string Label { get; set; } = string.Empty;
    public int? Meal { get; set; }
    public int? Budget { get; set; }
}
