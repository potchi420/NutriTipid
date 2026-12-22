using System.Globalization;
using System.Text.RegularExpressions;

namespace NutriTipid.Web.Services;

/// <summary>One of the dishes the dashboard's add list always offers, with its short name and letter dot.</summary>
public record QuickPick(string Key, int SeedFoodId, string ShortName, string Dot, string Color, string? Ink);

/// <summary>
/// Pure rules of the food log (no database): the week, the slots, the dashboard's quick picks and the checks on a
/// student's own food. The messages are the dashboard script's.
/// </summary>
public static class IntakeRules
{
    public const string NameMessage = "Give your food a name.";
    public const string KcalMessage = "Enter the calories in one serving.";
    public const string PriceMessage = "Enter the price, or 0 if it is free.";
    public const string NotSavedSuffix = " It was not saved or added.";
    public const string DayMessage = "Pick a day in this week.";
    public const string SlotMessage = "Pick a meal.";
    public const string GoneDishMessage = "That dish is no longer on the board.";
    public const string GoneEntryMessage = "That serving is already removed.";
    public const string GoneFoodMessage = "That food is no longer in your foods.";
    public const string FutureConfirmMessage = "You can confirm a day once it arrives.";
    public const string FutureAddMessage = "You can add food once that day arrives.";
    public const string NoPlanMessage = "There is no meal plan for this week yet. Open the meal planner.";
    public const string BeforePlanMessage = "Your plan started after that day.";

    /// <summary>Hidden private foods that record a confirmed meal from home.</summary>
    public const string HomeBreakfastNote = "builtin:home-breakfast";
    public const string HomeMealNote = "builtin:home-meal";
    public const string HomeBreakfastName = "Breakfast from home";
    public const string HomeMealName = "Packed from home";

    public const int NameLength = 40;
    public const int ServingLength = 30;
    public const string DefaultServing = "1 serving";

    /// <summary>FoodItem.Notes of a food the student typed in.</summary>
    public const string OwnFoodNote = "own";

    /// <summary>The one quick pick that is not a board dish. It is kept as a hidden private food of the student.</summary>
    public const string PandesalKey = "pandesal";
    public const string PandesalNote = "builtin:pandesal";
    public const string PandesalName = "Pandesal & kapeng barako";
    public const int PandesalKcal = 240;
    public const string PandesalAllergen = "Wheat";

    /// <summary>The dashboard's list, in its order. SeedFoodId is the catalogue dish (price, kcal and allergens come from the board).</summary>
    public static readonly IReadOnlyList<QuickPick> QuickPicks = new[]
    {
        new QuickPick("lugaw", 2, "Lugaw", "L", "#8A6D1B", null),
        new QuickPick("monggo", 9, "Monggo", "M", "#E8A415", "#1A2E22"),
        new QuickPick("adobo", 19, "Adobo", "A", "#5F6F65", null),
        new QuickPick("tinola", 65, "Tinola", "T", "#3E8E7E", null),
        new QuickPick("kangkong", 8, "Kangkong", "K", "#4C7A45", null),
        new QuickPick("arrozcaldo", 4, "Arroz caldo", "A", "#1F9D55", null),
    };

    /// <summary>Today in the Philippines (UTC+8, no daylight saving).</summary>
    public static DateOnly Today()
    {
        return DateOnly.FromDateTime(DateTime.UtcNow.AddHours(8));
    }

    /// <summary>The Monday of the week that holds the day.</summary>
    public static DateOnly Monday(DateOnly d)
    {
        return d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    }

    public static string Iso(DateOnly d)
    {
        return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public static bool TryIso(string? text, out DateOnly date)
    {
        return DateOnly.TryParseExact(text ?? string.Empty, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    /// <summary>The day must sit in the current Monday to Sunday week, like the dashboard's day strip.</summary>
    public static bool InCurrentWeek(DateOnly day, DateOnly today)
    {
        var monday = Monday(today);
        return day >= monday && day <= monday.AddDays(6);
    }

    /// <summary>Slot 0 to 3 (Breakfast, Lunch, Dinner, Snack) to MealTypeId 1 to 4.</summary>
    public static int MealTypeFor(int slot)
    {
        return slot + 1;
    }

    public static bool ValidSlot(int slot)
    {
        return slot >= 0 && slot <= 3;
    }

    /// <summary>Trim, collapse runs of spaces and cut to the input's maxlength.</summary>
    public static string CleanText(string? text, int max)
    {
        var t = Regex.Replace((text ?? string.Empty).Trim(), @"\s+", " ");
        return t.Length > max ? t.Substring(0, max).TrimEnd() : t;
    }

    /// <summary>The first failed check of the own food form as (message, field), or null.</summary>
    public static (string Message, string Field)? OwnFoodError(string cleanName, double? kcal, double? price)
    {
        if (cleanName.Length == 0) return (NameMessage, "name");
        if (kcal == null || !double.IsFinite(kcal.Value) || kcal.Value <= 0) return (KcalMessage, "kcal");
        if (price == null || !double.IsFinite(price.Value) || price.Value < 0) return (PriceMessage, "price");
        return null;
    }

    /// <summary>Math.min(3000, Math.max(1, Math.round(kcal))).</summary>
    public static int ClampKcal(double kcal)
    {
        return (int)Math.Min(3000, Math.Max(1, Math.Floor(kcal + 0.5)));
    }

    /// <summary>Math.min(999, Math.max(0, Math.round(price))).</summary>
    public static int ClampPrice(double price)
    {
        return (int)Math.Min(999, Math.Max(0, Math.Floor(price + 0.5)));
    }
}
