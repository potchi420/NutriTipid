using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Activity multiplier lookup, for example sedentary 1.2.
/// </summary>
public class ActivityLevel
{
    public int ActivityLevelId { get; set; }
    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;
    [MaxLength(60)]
    public string Name { get; set; } = string.Empty;
    public decimal Factor { get; set; }

    public ICollection<UserProfile> UserProfiles { get; set; } = new List<UserProfile>();
}
