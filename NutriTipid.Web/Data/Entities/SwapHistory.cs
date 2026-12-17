using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

public class SwapHistory
{
    public int SwapId { get; set; }
    public int UserId { get; set; }
    public int? DetailId { get; set; }
    public int OriginalFoodId { get; set; }
    public int SuggestedFoodId { get; set; }
    [MaxLength(200)]
    public string Reason { get; set; } = string.Empty;
    public decimal CostDiff { get; set; }
    public bool Accepted { get; set; }
    public DateTime CreatedAt { get; set; }

    public AppUser User { get; set; } = null!;
    public MealPlanDetail? Detail { get; set; }
    public FoodItem OriginalFood { get; set; } = null!;
    public FoodItem SuggestedFood { get; set; } = null!;
}
