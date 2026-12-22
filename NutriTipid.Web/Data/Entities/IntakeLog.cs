namespace NutriTipid.Web.Data.Entities;

public class IntakeLog
{
    public int LogId { get; set; }
    public int UserId { get; set; }
    public DateOnly LogDate { get; set; }
    public int MealTypeId { get; set; }
    public int FoodId { get; set; }
    public decimal Servings { get; set; }
    public decimal ActualCost { get; set; }
    /// <summary>Null for a serving the student added. 0 to 4 when the row records a planned meal they confirmed eating
    /// (the planner's slot: breakfast, lunch, dinner, snack, second snack).</summary>
    public int? PlanSlot { get; set; }

    public AppUser User { get; set; } = null!;
    public MealType MealType { get; set; } = null!;
    public FoodItem Food { get; set; } = null!;
}
