using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

public class FoodCategory
{
    public int CategoryId { get; set; }
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    public ICollection<FoodItem> FoodItems { get; set; } = new List<FoodItem>();
}
