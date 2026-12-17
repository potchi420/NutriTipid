namespace NutriTipid.Web.Data.Entities;

public class FoodAllergen
{
    public int FoodId { get; set; }
    public int AllergyId { get; set; }

    public FoodItem Food { get; set; } = null!;
    public Allergy Allergy { get; set; } = null!;
}
