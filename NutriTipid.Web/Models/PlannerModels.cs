namespace NutriTipid.Web.Models;

// The JSON the planner page draws. Property names go out camelCased and match what the page script reads.

public class WeekDto
{
    public int PlanId { get; set; }
    public string StartDate { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
    public double Budget { get; set; }
    public bool ExtraRice { get; set; }
    public RefsDto Refs { get; set; } = new();
    public List<List<RowDto>> Days { get; set; } = new();
    /// <summary>Per day: true when breakfast is packed from home (packedDay in the script).</summary>
    public bool[] FromHome { get; set; } = Array.Empty<bool>();
    public int SwapsUsed { get; set; }
    public WeekMessagesDto Messages { get; set; } = new();
    public BoostDto? Boost { get; set; }
    /// <summary>True for next week's plan.</summary>
    public bool Next { get; set; }
    /// <summary>The dishes the student hid.</summary>
    public List<HiddenDto> Hidden { get; set; } = new();
    /// <summary>Per day: a budget of its own, null on the usual budget.</summary>
    public double?[] DayBudgets { get; set; } = Array.Empty<double?>();
}

public class HiddenDto
{
    public int FoodId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class RefsDto
{
    public int Kcal { get; set; }
    public double Protein { get; set; }
    public double VitA { get; set; }
    public double VitC { get; set; }
    public double Iron { get; set; }
    public double SodiumLimit { get; set; }
    public bool Hypertension { get; set; }
    public AmdrDto Amdr { get; set; } = new();
}

public class AmdrDto
{
    public double[] Protein { get; set; } = Array.Empty<double>();
    public double[] Fat { get; set; } = Array.Empty<double>();
    public double[] Carb { get; set; } = Array.Empty<double>();
}

public class RowDto
{
    public string Slot { get; set; } = string.Empty;
    public bool Packed { get; set; }
    public bool Swapped { get; set; }
    /// <summary>Stays when the week is rebuilt.</summary>
    public bool Kept { get; set; }
    /// <summary>Marked as eaten.</summary>
    public bool Confirmed { get; set; }
    /// <summary>Still to come and not eaten: a rebuild may change it.</summary>
    public bool Open { get; set; }
    public MealDto Dish { get; set; } = new();
}

public class MealDto
{
    public int FoodId { get; set; }
    public int Cups { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Price { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double Carbs { get; set; }
    public double Fat { get; set; }
    public double Sodium { get; set; }
    public double Iron { get; set; }
    public double VitA { get; set; }
    public double VitC { get; set; }
    public List<string> Al { get; set; } = new();
    public string Dot { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string? Ink { get; set; }
    public string? Img { get; set; }
    public BaseDto? Base { get; set; }
    public List<PartDto> Parts { get; set; } = new();
    public bool Packed { get; set; }
    public bool Empty { get; set; }
    public bool Assumed { get; set; }
    /// <summary>Canteen, Carinderia or Both, null when not recorded.</summary>
    public string? SoldAt { get; set; }
}

public class BaseDto
{
    public string Name { get; set; } = string.Empty;
}

public class PartDto
{
    public string Name { get; set; } = string.Empty;
    public double Price { get; set; }
    public double Kcal { get; set; }
    public string? Serving { get; set; }
    public double? Grams { get; set; }
    public string? Method { get; set; }
    public string? SourceIds { get; set; }
    public string? Note { get; set; }
}

public class WeekMessagesDto
{
    public string Packed { get; set; } = string.Empty;
    public string Cover { get; set; } = string.Empty;
    public int FnriScore { get; set; }
    public string FnriWeak { get; set; } = string.Empty;
}

public class BoostDto
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Sub { get; set; } = string.Empty;
    public List<MealDto> Items { get; set; } = new();
}

public class SwapOptionsDto
{
    public List<CandidateDto> Candidates { get; set; } = new();
    public string Note { get; set; } = string.Empty;
}

public class CandidateDto
{
    public MealDto Dish { get; set; } = new();
    public bool Blocked { get; set; }
    public string Reason { get; set; } = string.Empty;
}

/// <summary>One meal of the "nutritipid-week" localStorage mirror, the shape of window.NutriTipidPlan().</summary>
public class PlanViewRow
{
    public string Day { get; set; } = string.Empty;
    public string Slot { get; set; } = string.Empty;
    public string Dish { get; set; } = string.Empty;
    public string Meal { get; set; } = string.Empty;
    public double Price { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double Carbs { get; set; }
    public double Fat { get; set; }
    public double Sodium { get; set; }
    public double Iron { get; set; }
    public double VitA { get; set; }
    public double VitC { get; set; }
    public List<string> Al { get; set; } = new();
    public bool Packed { get; set; }
    public int Cups { get; set; }
    public bool Assumed { get; set; }
    /// <summary>Letter dot the dashboard draws beside the meal.</summary>
    public string Dot { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string? Ink { get; set; }
}

public class PlanViewDto
{
    public int PlanId { get; set; }
    public string StartDate { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
    public List<List<PlanViewRow>> Rows { get; set; } = new();
}

// ---------- request bodies ----------

/// <summary>Choices the browser still keeps: the extra rice tick, and a goal switched to hold on the progress page.</summary>
public class PlannerRequest
{
    public bool ExtraRice { get; set; }
    public bool Hold { get; set; }
    /// <summary>The request is about next week's plan.</summary>
    public bool Next { get; set; }
}

public class GenerateRequest : PlannerRequest
{
    /// <summary>Optional, seven flags: keeps the breakfast choices when the week is rebuilt (extra rice toggle).</summary>
    public bool[]? FromHome { get; set; }
    /// <summary>The "Rebuild" button: avoid the dishes being replaced.</summary>
    public bool Fresh { get; set; }
}

public class KeepRequest : PlannerRequest
{
    public int Day { get; set; }
    public int Slot { get; set; }
    public bool Keep { get; set; }
}

public class TodayBudgetRequest : PlannerRequest
{
    /// <summary>Pesos for the picked meals. Null = back to the usual budget.</summary>
    public double? Amount { get; set; }
    /// <summary>0 breakfast, 1 lunch, 2 dinner, 3 snacks. Null = every meal not eaten yet.</summary>
    public List<int>? Slots { get; set; }
}

public class UnavailableRequest : PlannerRequest
{
    public int FoodId { get; set; }
}

public class HideRequest : PlannerRequest
{
    public int FoodId { get; set; }
    public bool Hide { get; set; }
}

public class SwapRequest : PlannerRequest
{
    public int Day { get; set; }
    public int Slot { get; set; }
    public int FoodId { get; set; }
    public int Cups { get; set; }
}

public class BreakfastRequest : PlannerRequest
{
    public int Day { get; set; }
    public bool FromHome { get; set; }
}
