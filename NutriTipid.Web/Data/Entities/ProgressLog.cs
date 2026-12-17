using System.ComponentModel.DataAnnotations;

namespace NutriTipid.Web.Data.Entities;

/// <summary>
/// One row per user per day.
/// </summary>
public class ProgressLog
{
    public int ProgressId { get; set; }
    public int UserId { get; set; }
    public DateOnly LogDate { get; set; }
    public decimal? WeightKg { get; set; }
    [MaxLength(200)]
    public string? Notes { get; set; }

    public AppUser User { get; set; } = null!;
}
