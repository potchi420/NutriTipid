using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// NONE, SODIUM_CAP_TIGHTEN, MAINTAIN_IRON_BOOST or BLOCK_GOAL_CHANGE.
/// </summary>
public class HealthCondition
{
    public int ConditionId { get; set; }
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(30)]
    public string SolverAction { get; set; } = "NONE";

    public ICollection<UserHealthCondition> UserHealthConditions { get; set; } = new List<UserHealthCondition>();
}
