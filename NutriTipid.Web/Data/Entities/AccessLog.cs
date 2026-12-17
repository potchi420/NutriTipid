using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

public class AccessLog
{
    public int AccessId { get; set; }
    public int ViewerId { get; set; }
    public int ViewedUserId { get; set; }
    [MaxLength(50)]
    public string Action { get; set; } = string.Empty;
    public DateTime AccessedAt { get; set; }

    public AppUser Viewer { get; set; } = null!;
    public AppUser ViewedUser { get; set; } = null!;
}
