using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// One profile per user. ClinicAccess is the opt-in consent for clinic viewing.
/// </summary>
public class UserProfile
{
    public int ProfileId { get; set; }
    public int UserId { get; set; }
    public int Age { get; set; }
    [MaxLength(10)]
    public string Sex { get; set; } = string.Empty;
    public decimal HeightCm { get; set; }
    public decimal WeightKg { get; set; }
    public decimal? TargetKg { get; set; }
    public int ActivityLevelId { get; set; }
    public decimal DailyBudget { get; set; }
    [MaxLength(10)]
    public string CalorieGoal { get; set; } = string.Empty;
    public int CalorieTarget { get; set; }
    public bool ClinicAccess { get; set; } = false;

    public AppUser User { get; set; } = null!;
    public ActivityLevel ActivityLevel { get; set; } = null!;
    public ICollection<UserHealthCondition> HealthConditions { get; set; } = new List<UserHealthCondition>();
    public ICollection<UserAllergy> Allergies { get; set; } = new List<UserAllergy>();
}
