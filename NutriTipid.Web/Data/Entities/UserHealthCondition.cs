namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Junction between UserProfile and HealthCondition.
/// </summary>
public class UserHealthCondition
{
    public int ProfileId { get; set; }
    public int ConditionId { get; set; }

    public UserProfile Profile { get; set; } = null!;
    public HealthCondition Condition { get; set; } = null!;
}
