using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

public class MealType
{
    public int MealTypeId { get; set; }
    [MaxLength(20)]
    public string Name { get; set; } = string.Empty;

    public ICollection<MealPlanDetail> MealPlanDetails { get; set; } = new List<MealPlanDetail>();
    public ICollection<IntakeLog> IntakeLogs { get; set; } = new List<IntakeLog>();
}
