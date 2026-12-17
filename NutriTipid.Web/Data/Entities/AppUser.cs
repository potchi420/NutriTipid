using Microsoft.AspNetCore.Identity;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// Login account (ASP.NET Identity user with an int key). UserName and Email come from IdentityUser.
/// IsActive is the admin deactivate switch. RemovedAt is set when an admin removes the account (soft delete).
/// </summary>
public class AppUser : IdentityUser<int>
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
    public DateTime? RemovedAt { get; set; }

    public UserProfile? Profile { get; set; }
    public ICollection<MealPlan> MealPlans { get; set; } = new List<MealPlan>();
    public ICollection<SwapHistory> Swaps { get; set; } = new List<SwapHistory>();
    public ICollection<IntakeLog> IntakeLogs { get; set; } = new List<IntakeLog>();
    public ICollection<ProgressLog> ProgressLogs { get; set; } = new List<ProgressLog>();
    public ICollection<PriceHistory> PriceChanges { get; set; } = new List<PriceHistory>();
    public ICollection<AccessLog> ViewsMade { get; set; } = new List<AccessLog>();
    public ICollection<AccessLog> ViewsReceived { get; set; } = new List<AccessLog>();
}
