using NutriTipid.Web.Services;

namespace NutriTipid.Web.Models;

/// <summary>One student's week on paper, the same page for the student and the clinic.</summary>
public class WeekReport
{
    public int StudentId { get; set; }
    public string Student { get; set; } = string.Empty;
    public DateOnly Monday { get; set; }
    public DateOnly Made { get; set; }
    /// <summary>The weeks that can be opened, oldest first.</summary>
    public List<DateOnly> Weeks { get; set; } = new();
    public Targets Targets { get; set; } = new(100, 0, null);
    /// <summary>Lose, Maintain or Gain as stored.</summary>
    public string Goal { get; set; } = string.Empty;
    public double? TargetKg { get; set; }
    public WeekStats Stats { get; set; } = null!;
    public List<ReportDay> Days { get; set; } = new();
    public List<WeighIn> WeighIns { get; set; } = new();
    /// <summary>The last weigh-in before this week, null when there is none.</summary>
    public WeighIn? Before { get; set; }
    public List<ReportSwap> Swaps { get; set; } = new();
    public string SwapLine { get; set; } = string.Empty;
    /// <summary>The clinic referral for the student's conditions or BMI, empty when there is none.</summary>
    public string Referral { get; set; } = string.Empty;
    /// <summary>Set on the clinic's copy: who opened it, for the access note.</summary>
    public string? Viewer { get; set; }
}

public class ReportDay
{
    public DateOnly Date { get; set; }
    public bool Future { get; set; }
    public DayStats Stats { get; set; } = null!;
    /// <summary>What was eaten: confirmed planned meals, then added food.</summary>
    public List<string> Eaten { get; set; } = new();
}

public record ReportSwap(string From, string To, double CostDiff);
