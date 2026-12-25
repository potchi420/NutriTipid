using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Generated 7 day plan. Status is Active or Archived.
/// </summary>
public class MealPlan
{
    public int PlanId { get; set; }
    public int UserId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalCost { get; set; }
    public decimal AvgFnriScore { get; set; }
    [MaxLength(20)]
    public string Status { get; set; } = "Active";
    public DateTime CreatedAt { get; set; }
    /// <summary>Built with up to 3 cups of rice per meal.</summary>
    public bool ExtraRice { get; set; }

    public AppUser User { get; set; } = null!;
    public ICollection<MealPlanDetail> Details { get; set; } = new List<MealPlanDetail>();
}
