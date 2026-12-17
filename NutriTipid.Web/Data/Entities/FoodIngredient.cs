namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Qty is the tray total divided by servings.
/// </summary>
public class FoodIngredient
{
    public int FoodId { get; set; }
    public int IngredientId { get; set; }
    public decimal Qty { get; set; }

    public FoodItem Food { get; set; } = null!;
    public Ingredient Ingredient { get; set; } = null!;
}
