using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Allergen group lookup (Shellfish, Fish, Egg, Milk, Peanut, Wheat, Soy).
/// </summary>
public class Allergy
{
    public int AllergyId { get; set; }
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    public ICollection<UserAllergy> UserAllergies { get; set; } = new List<UserAllergy>();
    public ICollection<FoodAllergen> FoodAllergens { get; set; } = new List<FoodAllergen>();
}
