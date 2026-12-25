namespace NutriTipid.Web.Data.Entities;

/// <summary>A day the student has less (or more) to spend than usual. Amount covers all of that day's meals.</summary>
public class DayBudget
{
    public int UserId { get; set; }
    public DateOnly BudgetDate { get; set; }
    public decimal Amount { get; set; }

    public AppUser User { get; set; } = null!;
}
