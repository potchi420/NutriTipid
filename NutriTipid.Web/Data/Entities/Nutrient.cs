using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

public class Nutrient
{
    public int NutrientId { get; set; }
    [MaxLength(20)]
    public string Code { get; set; } = string.Empty;
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(10)]
    public string Unit { get; set; } = string.Empty;

    public ICollection<FoodNutrient> FoodNutrients { get; set; } = new List<FoodNutrient>();
}
