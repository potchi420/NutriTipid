namespace NutriTipid.Web.Data.Entities;

/// <summary>A board dish the student does not want in their plans.</summary>
public class UserHiddenFood
{
    public int UserId { get; set; }
    public int FoodId { get; set; }

    public AppUser User { get; set; } = null!;
    public FoodItem Food { get; set; } = null!;
}
