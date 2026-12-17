namespace NutriTipid.Web.Data.Entities;

public class PriceHistory
{
    public int PriceId { get; set; }
    public int FoodId { get; set; }
    public decimal OldPrice { get; set; }
    public decimal NewPrice { get; set; }
    public int UpdatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }

    public FoodItem Food { get; set; } = null!;
    public AppUser UpdatedByUser { get; set; } = null!;
}
