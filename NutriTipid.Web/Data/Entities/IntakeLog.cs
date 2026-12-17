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

    public AppUser User { get; set; } = null!;
    public MealType MealType { get; set; } = null!;
    public FoodItem Food { get; set; } = null!;
}
