using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

public class Ingredient
{
    public int IngredientId { get; set; }
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(20)]
    public string Unit { get; set; } = string.Empty;

    public ICollection<FoodIngredient> FoodIngredients { get; set; } = new List<FoodIngredient>();
}
