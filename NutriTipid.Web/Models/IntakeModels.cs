namespace NutriTipid.Web.Models;

// The food log as the dashboard reads it. Property names go out camelCased; the short ones (n, p, k, c, al) are the
// names the page script already used for a dish.

public class IntakeWeekDto
{
    public string Today { get; set; } = string.Empty;
    public string WeekStart { get; set; } = string.Empty;
    /// <summary>The add list's fixed dishes, with the board's price, kcal and allergens.</summary>
    public List<IntakeFoodDto> Picks { get; set; } = new();
    /// <summary>The student's own foods.</summary>
    public List<IntakeFoodDto> Foods { get; set; } = new();
    /// <summary>The servings the student added (confirmed planned meals are in Stats.Days[].Meals).</summary>
    public List<IntakeEntryDto> Entries { get; set; } = new();
    /// <summary>The planned meals and every computed figure, from StatsService.</summary>
    public StatsDto Stats { get; set; } = null!;
}

public class IntakeFoodDto
{
    /// <summary>Quick pick key, or "cf-{foodId}" for an own food.</summary>
    public string Id { get; set; } = string.Empty;
    /// <summary>0 only for a quick pick that has no FoodItem row yet (pandesal).</summary>
    public int FoodId { get; set; }
    public string? Pick { get; set; }
    public string N { get; set; } = string.Empty;
    public string Serving { get; set; } = string.Empty;
    public double P { get; set; }
    public double K { get; set; }
    public List<string> Al { get; set; } = new();
    public string Dot { get; set; } = string.Empty;
    public string C { get; set; } = string.Empty;
    public string? Ink { get; set; }
    public bool Custom { get; set; }
}

/// <summary>One logged serving (one IntakeLog row). p is what it cost when it was logged.</summary>
public class IntakeEntryDto
{
    public int LogId { get; set; }
    public string Date { get; set; } = string.Empty;
    public int Slot { get; set; }
    public int FoodId { get; set; }
    public string N { get; set; } = string.Empty;
    public string Serving { get; set; } = string.Empty;
    public double P { get; set; }
    public double K { get; set; }
    public string Dot { get; set; } = string.Empty;
    public string C { get; set; } = string.Empty;
    public string? Ink { get; set; }
    public bool Custom { get; set; }
}

// ---------- request bodies ----------

public class ConfirmRequest
{
    /// <summary>yyyy-MM-dd inside the current week, not in the future; empty means today.</summary>
    public string? Date { get; set; }
    /// <summary>Planner slot 0 to 4, null for every planned meal of the day.</summary>
    public int? Slot { get; set; }
}

public class AddIntakeRequest
{
    /// <summary>yyyy-MM-dd inside the current week; empty means today.</summary>
    public string? Date { get; set; }
    public int Slot { get; set; }
    public int FoodId { get; set; }
    public string? Pick { get; set; }
}

public class OwnFoodRequest
{
    public string? Date { get; set; }
    public int Slot { get; set; }
    public string? Name { get; set; }
    public string? Serving { get; set; }
    public double? Kcal { get; set; }
    public double? Price { get; set; }
    public List<string>? Allergens { get; set; }
}
