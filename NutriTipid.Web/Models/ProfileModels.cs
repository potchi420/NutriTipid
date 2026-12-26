using System.Globalization;
using System.Text.Json.Serialization;
using NutriTipid.Web.Data.Entities;

namespace NutriTipid.Web.Models;

/// <summary>
/// The profile in exactly the shape the prototype keeps in localStorage "nutritipid-profile" (camelCase names),
/// so the page scripts read it unchanged. Weight is kg and height is cm; weightUnit and heightUnit only remember
/// which unit the form shows. activity is the multiplier as text ("1.375"). conditions and allergies hold
/// "None" when empty. consent is the clinic sharing tick (UserProfile.ClinicAccess), study the
/// study export tick (StudyConsent).
/// </summary>
public class ProfileDto
{
    [JsonPropertyName("age")] public double? Age { get; set; }
    [JsonPropertyName("sex")] public string? Sex { get; set; }
    [JsonPropertyName("weight")] public double? Weight { get; set; }
    [JsonPropertyName("weightUnit")] public string? WeightUnit { get; set; }
    [JsonPropertyName("height")] public double? Height { get; set; }
    [JsonPropertyName("heightUnit")] public string? HeightUnit { get; set; }
    [JsonPropertyName("activity")] public string? Activity { get; set; }
    [JsonPropertyName("activityLabel")] public string? ActivityLabel { get; set; }
    [JsonPropertyName("targetKg")] public double? TargetKg { get; set; }
    [JsonPropertyName("goal")] public string? Goal { get; set; }
    [JsonPropertyName("budget")] public double? Budget { get; set; }
    [JsonPropertyName("conditions")] public List<string>? Conditions { get; set; }
    [JsonPropertyName("allergies")] public List<string>? Allergies { get; set; }
    [JsonPropertyName("consent")] public bool Consent { get; set; }
    [JsonPropertyName("study")] public bool Study { get; set; }
}

/// <summary>Same shape as AuthResult: ok, message, field, plus the saved profile.</summary>
public class ProfileResult
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
    [JsonPropertyName("field")] public string? Field { get; set; }
    [JsonPropertyName("profile")] public ProfileDto? Profile { get; set; }

    public static ProfileResult Fail(string message, string? field = null)
    {
        return new ProfileResult { Ok = false, Message = message, Field = field };
    }

    public static ProfileResult Success(string message, ProfileDto profile)
    {
        return new ProfileResult { Ok = true, Message = message, Profile = profile };
    }
}

/// <summary>Converts between the database row (Male/Female, Lose/Maintain/Gain) and the prototype shape (M/F, lose/hold/gain).</summary>
public static class ProfileMapper
{
    public static string SexCodeFromDb(string sex)
    {
        return sex == "Male" ? "M" : sex == "Female" ? "F" : "Other";
    }

    public static string SexToDb(string code)
    {
        return code == "M" ? "Male" : code == "F" ? "Female" : "Other";
    }

    public static string GoalFromDb(string goal)
    {
        return goal == "Lose" ? "lose" : goal == "Gain" ? "gain" : "hold";
    }

    public static string GoalToDb(string goal)
    {
        return goal == "lose" ? "Lose" : goal == "gain" ? "Gain" : "Maintain";
    }

    /// <summary>The activity multiplier as the browser stores it: "1.2", "1.375", "1.55", "1.725", "1.9".</summary>
    public static string FactorText(decimal factor)
    {
        return ExactFactor(factor).ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// ActivityLevel.Factor is stored with two decimals, so 1.375 comes back as 1.38 and 1.725 as 1.73.
    /// This gives the real multiplier again.
    /// </summary>
    public static decimal ExactFactor(decimal factor)
    {
        foreach (var exact in new[] { 1.2m, 1.375m, 1.55m, 1.725m, 1.9m })
        {
            if (Math.Round(exact, 2, MidpointRounding.AwayFromZero) == Math.Round(factor, 2, MidpointRounding.AwayFromZero)) return exact;
        }
        return factor;
    }

    /// <summary>Needs ActivityLevel, HealthConditions.Condition and Allergies.Allergy loaded.</summary>
    public static ProfileDto ToDto(UserProfile p)
    {
        return ToDto(
            p,
            p.ActivityLevel,
            p.HealthConditions.OrderBy(c => c.ConditionId).Select(c => c.Condition.Name),
            p.Allergies.OrderBy(a => a.AllergyId).Select(a => a.Allergy.Name));
    }

    public static ProfileDto ToDto(UserProfile p, ActivityLevel level, IEnumerable<string> conditions, IEnumerable<string> allergies)
    {
        var cons = conditions.ToList();
        var alls = allergies.ToList();
        return new ProfileDto
        {
            Age = p.Age,
            Sex = SexCodeFromDb(p.Sex),
            Weight = (double)p.WeightKg,
            WeightUnit = "kg",
            Height = (double)p.HeightCm,
            HeightUnit = "cm",
            Activity = FactorText(level.Factor),
            ActivityLabel = level.Name,
            TargetKg = p.TargetKg.HasValue ? (double)p.TargetKg.Value : null,
            Goal = GoalFromDb(p.CalorieGoal),
            Budget = (double)p.DailyBudget,
            Conditions = cons.Count > 0 ? cons : new List<string> { "None" },
            Allergies = alls.Count > 0 ? alls : new List<string> { "None" },
            Consent = p.ClinicAccess,
            Study = p.StudyConsent
        };
    }
}
