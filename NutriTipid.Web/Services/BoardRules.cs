namespace NutriTipid.Web.Services;

/// <summary>
/// The food board's pure validation rules, with the prototype's messages (admin.html scripts). No database here,
/// so the unit tests can call them directly.
/// </summary>
public static class BoardRules
{
    public const int MaxNameLength = 60;
    public const int MaxAllergenLength = 50;
    public const double MaxPrice = 9995;
    public const double MaxNutrient = 9999;

    public const string PesoMessage = "Use a peso amount.";
    public const string PriceMessage = "Vendors round to fives.";
    public const string PriceTooHighMessage = "Price looks off. Use under P10,000.";
    public const string WholeMessage = "kcal and protein need whole numbers.";
    public const string NutrientTooHighMessage = "A nutrient value looks too high.";
    public const string OtherNutrientMessage = "Use zero or more, or leave a nutrient blank when it is not known.";
    public const string NameRequiredMessage = "Give the dish a name.";
    public const string NameTakenMessage = "That name is already on the board.";
    public const string NameTooLongMessage = "Keep the name to 60 characters or fewer.";
    public const string AllergenRequiredMessage = "Give the allergen a name.";
    public const string AllergenTakenMessage = "Already in the lookup.";
    public const string AllergenTooLongMessage = "Keep the name to 50 characters or fewer.";

    /// <summary>True for a finite whole number that is a multiple of 5 (zero counts, the price check rules it out separately).</summary>
    public static bool IsMultipleOfFive(double value)
    {
        return IsWhole(value) && value % 5 == 0;
    }

    /// <summary>True for a finite whole number.</summary>
    public static bool IsWhole(double value)
    {
        return !double.IsNaN(value) && !double.IsInfinity(value) && Math.Round(value) == value;
    }

    /// <summary>
    /// Price rule: a positive whole multiple of 5. The inline price editor says "Use a peso amount." for anything that is
    /// not above zero; the dish sheet says "Vendors round to fives." for every bad price (dishForm = true).
    /// </summary>
    public static string? PriceError(double? price, bool dishForm)
    {
        var bad = dishForm ? PriceMessage : PesoMessage;
        if (price == null || double.IsNaN(price.Value) || double.IsInfinity(price.Value))
        {
            return bad;
        }
        var v = price.Value;
        if (!(v > 0))
        {
            return bad;
        }
        if (!IsMultipleOfFive(v))
        {
            return PriceMessage;
        }
        if (v > MaxPrice)
        {
            return PriceTooHighMessage;
        }
        return null;
    }

    /// <summary>Trim and collapse runs of white space, so "  Pork   sisig " and "Pork sisig" are the same name.</summary>
    public static string CleanName(string? name)
    {
        var parts = (name ?? string.Empty).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", parts);
    }

    /// <summary>Dish name rule: required, at most 60 characters, and not used by another dish (compared without case).</summary>
    public static string? NameError(string? cleanName, IEnumerable<string> taken)
    {
        if (string.IsNullOrEmpty(cleanName))
        {
            return NameRequiredMessage;
        }
        if (cleanName.Length > MaxNameLength)
        {
            return NameTooLongMessage;
        }
        foreach (var other in taken)
        {
            if (string.Equals(other, cleanName, StringComparison.OrdinalIgnoreCase))
            {
                return NameTakenMessage;
            }
        }
        return null;
    }

    /// <summary>kcal and protein rule: whole numbers, zero or more.</summary>
    public static string? WholeError(double? kcal, double? protein)
    {
        if (kcal == null || protein == null)
        {
            return WholeMessage;
        }
        var k = kcal.Value;
        var p = protein.Value;
        if (!IsWhole(k) || !IsWhole(p) || k < 0 || p < 0)
        {
            return WholeMessage;
        }
        if (k > MaxNutrient || p > MaxNutrient)
        {
            return NutrientTooHighMessage;
        }
        return null;
    }

    /// <summary>Allergen lookup rule: a name, at most 50 characters, and new (compared without case).</summary>
    public static string? AllergenNameError(string? cleanName, IEnumerable<string> existing)
    {
        if (string.IsNullOrEmpty(cleanName))
        {
            return AllergenRequiredMessage;
        }
        if (cleanName.Length > MaxAllergenLength)
        {
            return AllergenTooLongMessage;
        }
        foreach (var other in existing)
        {
            if (string.Equals(other, cleanName, StringComparison.OrdinalIgnoreCase))
            {
                return AllergenTakenMessage;
            }
        }
        return null;
    }

    /// <summary>The foods.js category key for a FoodCategory name (rice, egg, veggie, ulam, seafood, snack).</summary>
    public static string CatKey(string? categoryName)
    {
        switch ((categoryName ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "rice meal":
            case "rice":
                return "rice";
            case "egg":
                return "egg";
            case "vegetable":
            case "veggie":
                return "veggie";
            case "seafood":
                return "seafood";
            case "snack":
                return "snack";
            default:
                return "ulam";
        }
    }

    /// <summary>The three labels the dish sheet offers, like foods.js catLabel.</summary>
    public static string CatLabel(string catKey)
    {
        return catKey == "rice" ? "Rice meal" : catKey == "snack" ? "Snack" : "Ulam";
    }

    /// <summary>FoodCategory name behind a sheet label, or null when the label is not one of the three.</summary>
    public static string? CategoryNameForLabel(string? label)
    {
        switch ((label ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "ulam":
                return "Ulam";
            case "rice meal":
                return "Rice meal";
            case "snack":
                return "Snack";
            default:
                return null;
        }
    }

    /// <summary>The badge name the board shows: only the three composition tables, never Computed or Surveyed.</summary>
    public static string? TableSource(string? sourceName)
    {
        return sourceName == "PhilFCT" || sourceName == "FNRI" || sourceName == "USDA" ? sourceName : null;
    }

    /// <summary>Carbs, fat, sodium, iron, vitamins A and C: empty is allowed (not known), else zero or more, decimals are fine.</summary>
    public static string? OtherNutrientError(IEnumerable<double?> amounts)
    {
        foreach (var amount in amounts)
        {
            if (amount is not { } v) continue;
            if (double.IsNaN(v) || double.IsInfinity(v) || v < 0) return OtherNutrientMessage;
            if (v > MaxNutrient) return NutrientTooHighMessage;
        }
        return null;
    }

    public const int ServingLength = 80;

    public static string? Serving(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Both are optional. Grams must be a sensible weight when given.</summary>
    public static string? ServingError(string? serving, double? grams)
    {
        if ((Serving(serving)?.Length ?? 0) > ServingLength) return "Keep the serving under " + (ServingLength + 1) + " characters.";
        if (grams is { } g && (double.IsNaN(g) || g < 0 || g > 2000)) return "Use a serving weight from 0 to 2,000 grams, or leave it blank.";
        return null;
    }

    /// <summary>FoodItem.SoldAt values. Empty means not recorded.</summary>
    public static readonly string[] Sellers = { "Canteen", "Carinderia", "Both" };

    public static string? Seller(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static bool SellerOk(string? value) => Seller(value) is not { } v || Sellers.Contains(v);

    /// <summary>
    /// FoodSource name and DataMethod for the sheet's "Nutrient source". A table source is Direct data; "Computed" (the
    /// default, a computed estimate with no table behind it) is stored as the dictionary's Surveyed source with method Estimate.
    /// Null when the selection is not one of the four.
    /// </summary>
    public static (string Source, string Method)? SourceFor(string? selection)
    {
        var s = (selection ?? string.Empty).Trim();
        if (s.Length == 0 || string.Equals(s, "Computed", StringComparison.OrdinalIgnoreCase))
        {
            return ("Surveyed", "Estimate");
        }
        foreach (var t in new[] { "PhilFCT", "FNRI", "USDA" })
        {
            if (string.Equals(s, t, StringComparison.OrdinalIgnoreCase))
            {
                return (t, "Direct");
            }
        }
        return null;
    }
}
