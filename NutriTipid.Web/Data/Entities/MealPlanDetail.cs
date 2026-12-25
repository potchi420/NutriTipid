namespace NutriTipid.Web.Data.Entities;

public class MealPlanDetail
{
    public int DetailId { get; set; }
    public int PlanId { get; set; }
    public int DayNo { get; set; }
    public int MealTypeId { get; set; }
    public int FoodId { get; set; }
    public decimal Servings { get; set; }
    public decimal Cost { get; set; }
    /// <summary>The student keeps this meal: rebuilding the week leaves it alone.</summary>
    public bool Kept { get; set; }

    public MealPlan Plan { get; set; } = null!;
    public MealType MealType { get; set; } = null!;
    public FoodItem Food { get; set; } = null!;
    public ICollection<SwapHistory> Swaps { get; set; } = new List<SwapHistory>();
}
