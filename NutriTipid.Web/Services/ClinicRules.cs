using System.Globalization;

namespace NutriTipid.Web.Services;

/// <summary>Pure rules of the clinic view (no database): the BMI band, initials and avatar colour.
/// The week figures come from StatsRules, the same ones the student sees.</summary>
public static class ClinicRules
{
    public const string BlockedMessage = "Consent not on record, access blocked.";
    public const string NoRecordMessage = "No student record matches that link.";
    public const string ViewAction = "view dashboard";
    public const string ReportAction = "view weekly report";

    private static readonly string[] Colors =
    {
        "#1F9D55", "#3E8E7E", "#B7791F", "#5F6F65", "#4C7A45", "#7A4A21", "#A34A24", "#4A7E96",
    };

    /// <summary>BMI to one decimal, null without a weight and height.</summary>
    public static double? Bmi(double kg, double heightCm)
    {
        if (!(kg > 0) || !(heightCm > 0)) return null;
        return Math.Floor(kg / Math.Pow(heightCm / 100, 2) * 10 + 0.5) / 10;
    }

    /// <summary>Label and pill class.</summary>
    public static string[] BmiCategory(double bmi)
    {
        if (bmi < 18.5) return new[] { "Underweight", "is-warn" };
        if (bmi < 25) return new[] { "Normal", "is-ok" };
        if (bmi < 30) return new[] { "Overweight", "is-warn" };
        return new[] { "Obese", "is-alert" };
    }

    public static string Initials(string name)
    {
        var letters = string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Substring(0, 1)));
        return (letters.Length > 2 ? letters.Substring(0, 2) : letters).ToUpperInvariant();
    }

    public static string Color(int userId) => Colors[Math.Abs(userId % Colors.Length)];

    public static string WeekLabel(DateOnly monday) => "Week of " + monday.ToString("MMM d", CultureInfo.InvariantCulture);
}
