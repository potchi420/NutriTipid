namespace NutriTipid.Web.Data.Entities;

public class FoodNutrient
{
    public int FoodId { get; set; }
    public int NutrientId { get; set; }
    public decimal AmountPerServing { get; set; }

    public FoodItem Food { get; set; } = null!;
    public Nutrient Nutrient { get; set; } = null!;
}
