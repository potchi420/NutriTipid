namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Junction between UserProfile and Allergy.
/// </summary>
public class UserAllergy
{
    public int ProfileId { get; set; }
    public int AllergyId { get; set; }

    public UserProfile Profile { get; set; } = null!;
    public Allergy Allergy { get; set; } = null!;
}
