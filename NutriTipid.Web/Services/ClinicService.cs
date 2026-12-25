using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// Read-only clinic view. Only students whose profile has ClinicAccess = true are ever listed or reported, and every
/// report view is written to AccessLog.
///
/// A week's numbers come from StatsService, the same figures the student sees: only confirmed planned meals and added
/// servings count as eaten.
/// </summary>
public class ClinicService
{
    private const int WeighInsShown = 6;
    private const int LogRows = 30;
    private static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

    private readonly AppDbContext _db;
    private readonly StatsService _stats;
    private readonly ReportService _reports;

    public ClinicService(AppDbContext db, StatsService stats, ReportService reports)
    {
        _reports = reports;
        _db = db;
        _stats = stats;
    }

    private sealed record Loaded(
        Dictionary<int, List<ProgressLog>> Weights,
        Dictionary<int, StatsService.Data> Stats);

    /// <summary>Active, not removed, Student role.</summary>
    private IQueryable<AppUser> Students()
    {
        return _db.Users.AsNoTracking().Where(u => u.IsActive && u.RemovedAt == null
            && _db.UserRoles.Any(ur => ur.UserId == u.Id
                && _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.Student)));
    }

    /// <summary>The profiles the clinic may see: a student who switched sharing on.</summary>
    private IQueryable<UserProfile> Consented()
    {
        return _db.UserProfiles.AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.ActivityLevel)
            .Where(p => p.ClinicAccess && Students().Any(u => u.Id == p.UserId));
    }

    public async Task<ClinicListDto> ListAsync(string? query)
    {
        var profiles = await Consented().ToListAsync();
        var dto = new ClinicListDto
        {
            Sharing = profiles.Count,
            TotalStudents = await Students().CountAsync(),
        };

        var q = (query ?? string.Empty).Trim();
        if (q.Length > 0)
        {
            profiles = profiles.Where(p =>
                NameOf(p.User).Contains(q, StringComparison.OrdinalIgnoreCase)
                || (p.User.Email ?? string.Empty).Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var data = await LoadAsync(profiles.Select(p => p.UserId).ToList());
        foreach (var p in profiles.OrderBy(p => NameOf(p.User), StringComparer.OrdinalIgnoreCase))
        {
            var latestKg = data.Weights.TryGetValue(p.UserId, out var w) && w.Count > 0 ? (double?)w[w.Count - 1].WeightKg : null;
            var bmi = ClinicRules.Bmi(latestKg ?? (double)p.WeightKg, (double)p.HeightCm);
            var weeks = Weeks(data.Stats[p.UserId]);
            dto.Patients.Add(new ClinicPatientRow
            {
                Id = p.UserId,
                Name = NameOf(p.User),
                Email = p.User.Email ?? string.Empty,
                Initials = ClinicRules.Initials(NameOf(p.User)),
                Color = ClinicRules.Color(p.UserId),
                Budget = (double)p.DailyBudget,
                Bmi = bmi,
                BmiCat = bmi == null ? null : ClinicRules.BmiCategory(bmi.Value),
                LatestKg = latestKg,
                Summary = weeks.LastOrDefault(x => x.Summary != null)?.Summary,
            });
        }
        return dto;
    }

    /// <summary>
    /// One student's report, or a refusal message. A report is only returned after its AccessLog row is saved.
    /// </summary>
    public async Task<(ClinicReportDto? Report, string? Refused, bool NotFound)> ReportAsync(int studentId, AppUser viewer)
    {
        if (!await Students().AnyAsync(u => u.Id == studentId))
        {
            return (null, ClinicRules.NoRecordMessage, true);
        }
        var profile = await Consented().FirstOrDefaultAsync(p => p.UserId == studentId);
        if (profile == null)
        {
            return (null, ClinicRules.BlockedMessage, false);
        }

        var data = await LoadAsync(new List<int> { studentId });
        var weights = data.Weights.TryGetValue(studentId, out var all)
            ? all.Skip(Math.Max(0, all.Count - WeighInsShown)).ToList()
            : new List<ProgressLog>();
        var latestKg = weights.Count > 0 ? (double)weights[weights.Count - 1].WeightKg!.Value : (double)profile.WeightKg;
        var bmi = ClinicRules.Bmi(latestKg, (double)profile.HeightCm);
        var name = NameOf(profile.User);

        var at = DateTime.UtcNow;
        _db.AccessLogs.Add(new AccessLog
        {
            ViewerId = viewer.Id,
            ViewedUserId = studentId,
            Action = ClinicRules.ViewAction,
            AccessedAt = at,
        });
        await _db.SaveChangesAsync();

        var report = new ClinicReportDto
        {
            Id = studentId,
            Name = name,
            Email = profile.User.Email ?? string.Empty,
            Initials = ClinicRules.Initials(name),
            Color = ClinicRules.Color(studentId),
            Budget = (double)profile.DailyBudget,
            KcalTarget = profile.CalorieTarget,
            ProteinGoal = (int)Math.Floor((data.Stats[studentId].Targets.Refs?.Protein ?? 0) + 0.5),
            Bmi = bmi,
            BmiCat = bmi == null ? null : ClinicRules.BmiCategory(bmi.Value),
            Weight = weights.Select(w => new ClinicWeight
            {
                Label = ProgressService.FmtDate(w.LogDate),
                Kg = (double)w.WeightKg!.Value,
            }).ToList(),
            WeightDelta = weights.Count >= 2
                ? ProgressService.Round1((double)(weights[weights.Count - 1].WeightKg!.Value - weights[0].WeightKg!.Value))
                : 0,
            Weeks = Weeks(data.Stats[studentId]),
            LoggedAt = at,
            Viewer = NameOf(viewer),
        };
        return (report, null, false);
    }

    /// <summary>The printable weekly report of a consenting student, null for anyone else. Written to AccessLog first.</summary>
    public async Task<WeekReport?> WeekReportAsync(int studentId, string? week, AppUser viewer)
    {
        if (!await Consented().AnyAsync(p => p.UserId == studentId)) return null;
        _db.AccessLogs.Add(new AccessLog
        {
            ViewerId = viewer.Id,
            ViewedUserId = studentId,
            Action = ClinicRules.ReportAction,
            AccessedAt = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync();
        var report = await _reports.BuildAsync(studentId, week);
        if (report != null) report.Viewer = NameOf(viewer);
        return report;
    }

    /// <summary>Newest first, only entries about students who still share.</summary>
    public async Task<List<ClinicLogRow>> RecentLogAsync()
    {
        var shared = Consented().Select(p => p.UserId);
        return await _db.AccessLogs.AsNoTracking()
            .Where(a => shared.Contains(a.ViewedUserId))
            .OrderByDescending(a => a.AccessedAt)
            .ThenByDescending(a => a.AccessId)
            .Take(LogRows)
            .Select(a => new ClinicLogRow
            {
                Patient = a.ViewedUser.DisplayName ?? a.ViewedUser.Email ?? string.Empty,
                Action = a.Action,
                At = a.AccessedAt,
            })
            .ToListAsync();
    }

    // ---------- loading ----------

    /// <summary>Weigh-ins, plans and servings of the given (consented) students.</summary>
    private async Task<Loaded> LoadAsync(List<int> ids)
    {
        var weights = await _db.ProgressLogs.AsNoTracking()
            .Where(p => ids.Contains(p.UserId) && p.WeightKg != null)
            .OrderBy(p => p.LogDate)
            .ToListAsync();
        return new Loaded(
            weights.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToList()),
            await _stats.LoadAsync(ids));
    }

    /// <summary>Up to four weeks with a plan or a log, oldest first. Summary is null when nothing was eaten.</summary>
    private List<ClinicWeek> Weeks(StatsService.Data data)
    {
        var today = IntakeRules.Today();
        var thisMonday = IntakeRules.Monday(today);
        var weeks = new List<ClinicWeek>();
        for (var back = StatsService.WeeksShown - 1; back >= 0; back--)
        {
            var monday = thisMonday.AddDays(-7 * back);
            var sunday = monday.AddDays(6);
            var hasPlan = data.Plans.ContainsKey(monday);
            var hasLog = data.Intake.Any(l => l.LogDate >= monday && l.LogDate <= sunday);
            if (!hasPlan && !hasLog) continue;

            var week = new ClinicWeek { Label = ClinicRules.WeekLabel(monday) };
            if (hasPlan)
            {
                for (var day = 0; day < 7; day++)
                {
                    var meals = StatsService.Meals(data, monday.AddDays(day));
                    week.Plan.Add(new ClinicPlanDay
                    {
                        Day = DayNames[day],
                        Dishes = meals.Where(m => !m.FromHome).Select(m => m.Name).ToList(),
                        Total = meals.Sum(m => m.Price),
                    });
                }
            }
            var summary = _stats.Week(data, monday, today);
            week.Summary = summary.LoggedDays > 0 ? summary : null;
            weeks.Add(week);
        }
        return weeks;
    }

    private static string NameOf(AppUser user)
    {
        if (!string.IsNullOrWhiteSpace(user.DisplayName)) return user.DisplayName!;
        return user.Email ?? user.UserName ?? "Student";
    }
}
