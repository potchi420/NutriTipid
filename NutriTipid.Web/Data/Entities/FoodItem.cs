using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Canteen item. DataMethod is Direct, Computed or Estimate. ServingDescription, SourceRefs and Notes are additions that keep the research text.
/// </summary>
public class FoodItem
{
    public int FoodId { get; set; }
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public decimal ServingQty { get; set; }
    [MaxLength(20)]
    public string ServingUnit { get; set; } = string.Empty;
    public decimal ServingGrams { get; set; }
    [MaxLength(20)]
    public string DataMethod { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int SourceId { get; set; }
    public bool IsActive { get; set; } = true;
    [MaxLength(200)]
    public string? ServingDescription { get; set; }
    [MaxLength(2000)]
    public string? SourceRefs { get; set; }
    [MaxLength(300)]
    public string? Notes { get; set; }
    /// <summary>Null for board dishes. Set for a student's own food: private to that student, never on the board or in the planner.
    /// IsActive = false then means the student removed it from their foods (old intake rows still point at it).</summary>
    public int? OwnerUserId { get; set; }
    /// <summary>Where the dish is sold: Canteen, Carinderia or Both. Null until an admin records it.</summary>
    [MaxLength(20)]
    public string? SoldAt { get; set; }

    public FoodCategory Category { get; set; } = null!;
    public FoodSource Source { get; set; } = null!;
    public AppUser? Owner { get; set; }
    public ICollection<FoodNutrient> Nutrients { get; set; } = new List<FoodNutrient>();
    public ICollection<FoodIngredient> Ingredients { get; set; } = new List<FoodIngredient>();
    public ICollection<FoodAllergen> Allergens { get; set; } = new List<FoodAllergen>();
    public ICollection<PriceHistory> PriceHistory { get; set; } = new List<PriceHistory>();
}
