using System.Text.Json.Serialization;

namespace NutriTipid.Web.Models;

/// <summary>
/// JSON answer of every /api/admin endpoint: ok, message, field (the input to focus on failure) and data
/// (the refreshed list the page should draw). Same idea as AuthResult and ProfileResult.
/// </summary>
public class ApiResult
{
    public bool Ok { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Field { get; set; }
    public object? Data { get; set; }

    public static ApiResult Fail(string message, string? field = null)
    {
        return new ApiResult { Ok = false, Message = message, Field = field };
    }

    public static ApiResult Success(string message, object? data = null)
    {
        return new ApiResult { Ok = true, Message = message, Data = data };
    }
}

// ---------- request bodies ----------

public class PriceRequest
{
    public double? Price { get; set; }
}

public class ActiveRequest
{
    public bool Active { get; set; }
}

public class NameRequest
{
    public string? Name { get; set; }
}

public class RoleRequest
{
    public string? Role { get; set; }
}

/// <summary>Body of the add and edit dish calls. Cat is the sheet label (Ulam, Rice meal, Snack), Source the sheet's nutrient source.</summary>
public class DishRequest
{
    public string? Name { get; set; }
    public string? Cat { get; set; }
    public double? Price { get; set; }
    public double? Kcal { get; set; }
    public double? Protein { get; set; }
    /// <summary>The other six nutrients per serving. Null = not known, which is not the same as 0.</summary>
    public double? Carbs { get; set; }
    public double? Fat { get; set; }
    public double? Sodium { get; set; }
    public double? Iron { get; set; }
    public double? VitA { get; set; }
    public double? VitC { get; set; }
    /// <summary>How one serving looks, like "1 cup". Empty = not described.</summary>
    public string? Serving { get; set; }
    /// <summary>Weight of one serving. Null or 0 = not known.</summary>
    public double? Grams { get; set; }
    public List<string>? Allergens { get; set; }
    public string? Source { get; set; }
    /// <summary>Canteen, Carinderia or Both. Empty = not recorded.</summary>
    public string? SoldAt { get; set; }
}

// ---------- food board, admin side ----------

/// <summary>
/// One dish row for the admin board. Key never changes (the catalogue name for the 67 seeded dishes, the name for
/// admin-added ones), so photos and dots keep matching after a rename. Cat is the sheet label, RawCat the foods.js key.
/// </summary>
public class BoardDish
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Cat { get; set; } = string.Empty;
    public string RawCat { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double? Carbs { get; set; }
    public double? Fat { get; set; }
    public double? Sodium { get; set; }
    public double? Iron { get; set; }
    public double? VitA { get; set; }
    public double? VitC { get; set; }
    public string? Serving { get; set; }
    public double? Grams { get; set; }
    public List<string> Al { get; set; } = new();
    /// <summary>PhilFCT, FNRI or USDA, or null for computed and surveyed values (the board shows no badge for those).</summary>
    public string? Nsrc { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public bool Active { get; set; }
    /// <summary>Canteen, Carinderia or Both, null when not recorded.</summary>
    public string? SoldAt { get; set; }
    public bool Base { get; set; }
}

public class BoardAllergen
{
    public string Name { get; set; } = string.Empty;
    /// <summary>True when a dish or a student's allergy list uses it, so it cannot be removed.</summary>
    public bool Used { get; set; }
}

/// <summary>The optimizer as the console shows it: is it up, and who built the plans of the last seven days.</summary>
public class OptimizerStatus
{
    public bool Enabled { get; set; }
    public bool Online { get; set; }
    public int Milp { get; set; }
    public int Local { get; set; }
    /// <summary>Average seconds per plan, null without one.</summary>
    public double? Seconds { get; set; }
}

/// <summary>A dish students could not buy, over the last seven days. No names, only how many students.</summary>
public class BoardReport
{
    public int FoodId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Students { get; set; }
    public string LastDate { get; set; } = string.Empty;
    public bool Today { get; set; }
}

public class BoardSnapshot
{
    public List<BoardReport> Reports { get; set; } = new();
    public List<BoardDish> Dishes { get; set; } = new();
    public List<BoardAllergen> Allergens { get; set; } = new();
}

// ---------- food board, student side (the localStorage shapes board.js reads) ----------

/// <summary>The four board keys in the shape board.js and its consumers read: priceboard, dishes, dishmeta, allergens.</summary>
public class ClientBoard
{
    public ClientPriceBoard Priceboard { get; set; } = new();
    public ClientExtras Dishes { get; set; } = new();
    public ClientMetas Dishmeta { get; set; } = new();
    public ClientAllergens Allergens { get; set; } = new();
}

/// <summary>nutritipid-priceboard: v 2, price by dish key, and the keys of switched-off dishes.</summary>
public class ClientPriceBoard
{
    public int V { get; set; } = 2;
    public Dictionary<string, decimal> Prices { get; set; } = new();
    public List<string> Inactive { get; set; } = new();
}

/// <summary>nutritipid-dishes: the admin-added dishes. Fields the add form does not collect stay out of the JSON.</summary>
public class ClientExtras
{
    public List<ClientExtraDish> Extras { get; set; } = new();
}

public class ClientExtraDish
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public string Cat { get; set; } = string.Empty;
    public List<string> Al { get; set; } = new();
    public string Source { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Carbs { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Fat { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Sodium { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Iron { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? VitA { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? VitC { get; set; }
}

/// <summary>nutritipid-dishmeta: v 2, display edits of the seeded dishes keyed by the original catalogue name.</summary>
public class ClientMetas
{
    public int V { get; set; } = 2;
    public Dictionary<string, ClientMeta> Edits { get; set; } = new();
}

public class ClientMeta
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
    public string Cat { get; set; } = string.Empty;
    public List<string> Al { get; set; } = new();
    public double Kcal { get; set; }
    public double Protein { get; set; }
    /// <summary>The other nutrients as the database has them now, null when a value is not known.</summary>
    public double? Carbs { get; set; }
    public double? Fat { get; set; }
    public double? Sodium { get; set; }
    public double? Iron { get; set; }
    public double? VitA { get; set; }
    public double? VitC { get; set; }
    public string? Serving { get; set; }
    public double? Grams { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Source { get; set; }
}

/// <summary>nutritipid-allergens: v 2 and the lookup names from the Allergy table.</summary>
public class ClientAllergens
{
    public int V { get; set; } = 2;
    public List<string> List { get; set; } = new();
}

// ---------- console ----------

public class AccountRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    /// <summary>The label the console shows: Student, Clinic viewer or Admin.</summary>
    public string Role { get; set; } = string.Empty;
    /// <summary>The Identity role name: Student, Clinic or Admin.</summary>
    public string RoleKey { get; set; } = string.Empty;
    public bool Active { get; set; }
    /// <summary>False until the key sent at sign-up was entered.</summary>
    public bool Confirmed { get; set; }
    public bool Removed { get; set; }
    public DateTime CreatedAt { get; set; }
    /// <summary>True for the signed-in admin's own row (its edit and deactivate buttons stay off).</summary>
    public bool Self { get; set; }
}

public class PriceLogRow
{
    public string Food { get; set; } = string.Empty;
    public decimal Old { get; set; }
    public decimal New { get; set; }
    public string By { get; set; } = string.Empty;
    public DateTime At { get; set; }
}

public class AccessLogRow
{
    public string Patient { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Viewer { get; set; } = string.Empty;
    public DateTime At { get; set; }
}

public class LogsData
{
    public List<PriceLogRow> PriceHistory { get; set; } = new();
    public List<AccessLogRow> Access { get; set; } = new();
}
