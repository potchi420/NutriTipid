namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// A student could not buy a dish that day. The dish stays out of that student's plan for the day, and the admin sees
/// the report on the board until it is cleared.
/// </summary>
public class DishReport
{
    public int ReportId { get; set; }
    public int UserId { get; set; }
    public int FoodId { get; set; }
    public DateOnly ReportDate { get; set; }
    public DateTime? ClearedAt { get; set; }

    public AppUser User { get; set; } = null!;
    public FoodItem Food { get; set; } = null!;
}
