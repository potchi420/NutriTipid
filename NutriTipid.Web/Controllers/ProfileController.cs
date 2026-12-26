using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;
using NutriTipid.Web.Services;

namespace NutriTipid.Web.Controllers;

/// <summary>
/// Onboarding and profiler pages plus the profile JSON API. The API speaks the prototype's localStorage shape
/// (see ProfileDto) and validates with the prototype's rules and messages. The browser keeps lb and ft conversion;
/// the server stores metric. Antiforgery token goes in the RequestVerificationToken header like the auth pages.
/// </summary>
[Authorize(Roles = AppRoles.Student)]
public class ProfileController : Controller
{
    private const string GenericMessage = "Something went wrong. Try again.";
    private const double LbPerKg = 453592e-6;

    private readonly UserManager<AppUser> _users;
    private readonly AppDbContext _db;
    private readonly NutritionService _nutrition;

    public ProfileController(UserManager<AppUser> users, AppDbContext db, NutritionService nutrition)
    {
        _users = users;
        _db = db;
        _nutrition = nutrition;
    }

    [HttpGet("onboard")]
    public IActionResult Onboard()
    {
        return View();
    }

    [HttpGet("profiler")]
    public IActionResult Profiler()
    {
        return View();
    }

    // ---------- JSON API ----------

    /// <summary>The signed-in user's profile in the localStorage shape, 404 when none is saved yet.</summary>
    [HttpGet("api/profile")]
    public async Task<IActionResult> GetProfile()
    {
        var me = await _users.GetUserAsync(User);
        if (me == null)
        {
            return NotFound();
        }

        var profile = await _db.UserProfiles
            .AsNoTracking()
            .Include(p => p.ActivityLevel)
            .Include(p => p.HealthConditions).ThenInclude(c => c.Condition)
            .Include(p => p.Allergies).ThenInclude(a => a.Allergy)
            .FirstOrDefaultAsync(p => p.UserId == me.Id);
        if (profile == null)
        {
            return NotFound();
        }

        return Json(ProfileMapper.ToDto(profile));
    }

    /// <summary>Validate, compute goal and calorie target, then upsert the profile and its junction rows.</summary>
    [HttpPost("api/profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile([FromBody] ProfileDto? req)
    {
        if (req == null)
        {
            return Json(ProfileResult.Fail(GenericMessage));
        }

        var me = await _users.GetUserAsync(User);
        if (me == null)
        {
            return Json(ProfileResult.Fail(GenericMessage));
        }

        // age (profiler: adults only, 18 to 100)
        var a = req.Age ?? double.NaN;
        if (a > 0 && a < 18)
        {
            return Json(ProfileResult.Fail("NutriTipid is for adults 18 and over.", "age"));
        }
        if (!(a > 0) || a > 100)
        {
            return Json(ProfileResult.Fail("Age looks off. Use 18 to 100.", "age"));
        }

        // sex
        var sexCode = req.Sex ?? string.Empty;
        if (sexCode != "F" && sexCode != "M" && sexCode != "Other")
        {
            return Json(ProfileResult.Fail("Pick your sex.", "sex"));
        }

        // weight: the browser already sends kg, the unit only picks the message and the bounds it showed
        var wUnit = req.WeightUnit == "lb" ? "lb" : "kg";
        var w = req.Weight ?? double.NaN;
        var minKg = wUnit == "lb" ? 29.9 : 30.0;
        var maxKg = wUnit == "lb" ? 199.6 : 200.0;
        if (!(w > 0) || w < minKg || w > maxKg)
        {
            return Json(ProfileResult.Fail(
                wUnit == "kg" ? "Weight looks off. Use 30 to 200 kg." : "Weight looks off. Use 66 to 440 lb.", "weight"));
        }

        // height: cm 130 to 220, or 3 to 8 ft when the form was in feet (91 to 244 cm)
        var hUnit = req.HeightUnit == "ft" ? "ft" : "cm";
        var cm = req.Height ?? double.NaN;
        var minCm = hUnit == "ft" ? 91.0 : 130.0;
        var maxCm = hUnit == "ft" ? 244.0 : 220.0;
        if (!(cm > 0) || cm < minCm || cm > maxCm)
        {
            return Json(ProfileResult.Fail(
                hUnit == "cm" ? "Height looks off. Use 130 to 220 cm." : "Height looks off. Use 3 to 8 ft.", "height"));
        }

        // a condition can fix the goal: the calories stay at maintenance and the target is today's weight
        var kg = Math.Floor(w * 10 + 0.5) / 10;
        var held = _nutrition.HealthHold(new ProfileInput(Weight: kg, Height: cm, Conditions: req.Conditions)).Length > 0;
        if (held) req.TargetKg = kg;

        // target weight must sit inside the healthy range for the height
        if (!req.TargetKg.HasValue || double.IsNaN(req.TargetKg.Value))
        {
            return Json(ProfileResult.Fail("Pick a target weight.", "target"));
        }
        var tk = Math.Floor(req.TargetKg.Value * 10 + 0.5) / 10;
        var range = _nutrition.HealthyRange(cm);
        // the browser checks the unrounded feet-to-cm height, the stored one is rounded to whole cm
        var slack = hUnit == "ft" ? 0.2 : 0.0;
        if (!held && (tk < range.MinKg - slack || tk > range.MaxKg + slack))
        {
            string InUnit(double kgValue) =>
                (Math.Floor((wUnit == "lb" ? kgValue / LbPerKg : kgValue) * 10 + 0.5) / 10).ToString("F1", CultureInfo.InvariantCulture);
            return Json(ProfileResult.Fail(
                "Pick a target between " + InUnit(range.MinKg) + " and " + InUnit(range.MaxKg) + wUnit +
                ", the healthy range for your height.", "target"));
        }

        // budget (the profiler slider runs P50 to P500)
        var budget = req.Budget ?? double.NaN;
        if (!(budget >= 50) || budget > 500)
        {
            return Json(ProfileResult.Fail("Budget looks off. Use P50 to P500.", "budget"));
        }

        // activity level, matched by multiplier
        var factor = NutritionService.ParseFloat(req.Activity);
        var levels = await _db.ActivityLevels.AsNoTracking().ToListAsync();
        var level = levels.FirstOrDefault(l => !double.IsNaN(factor) && Math.Abs((double)ProfileMapper.ExactFactor(l.Factor) - factor) < 0.0001);
        if (level == null)
        {
            return Json(ProfileResult.Fail("Pick a weekly activity from the list.", "activity"));
        }

        // health conditions: names from the lookup, "None" means no rows
        var allConditions = await _db.HealthConditions.AsNoTracking().ToListAsync();
        var conditionIds = new HashSet<int>();
        var conditionNames = new List<string>();
        foreach (var raw in req.Conditions ?? new List<string>())
        {
            var t = (raw ?? string.Empty).Trim();
            if (t.Length == 0 || t.ToLowerInvariant() == "none") continue;
            var hit = allConditions.FirstOrDefault(c => c.Name.ToLowerInvariant() == t.ToLowerInvariant());
            if (hit == null)
            {
                return Json(ProfileResult.Fail("Pick health conditions from the list.", "conditions"));
            }
            if (conditionIds.Add(hit.ConditionId)) conditionNames.Add(hit.Name);
        }

        // allergies: the shared normaliser, anything it cannot place is refused instead of silently dropped
        var allAllergies = await _db.Allergies.AsNoTracking().ToListAsync();
        var known = allAllergies.Select(x => x.Name).ToList();
        var allergyNames = new List<string>();
        foreach (var raw in req.Allergies ?? new List<string>())
        {
            var t = (raw ?? string.Empty).Trim();
            if (t.Length == 0 || t.ToLowerInvariant() == "none") continue;
            var placed = _nutrition.NormalizeAllergens(new[] { t }, known);
            if (placed.Count == 0)
            {
                return Json(ProfileResult.Fail("Pick allergies from the list.", "allergies"));
            }
            if (!allergyNames.Contains(placed[0])) allergyNames.Add(placed[0]);
        }
        var allergyIds = allAllergies
            .Where(x => allergyNames.Contains(x.Name))
            .Select(x => x.AllergyId)
            .ToHashSet();

        // goal and calorie target come from the shared nutrition rules, never from the client
        var factorText = ProfileMapper.FactorText(level.Factor);
        var input = new ProfileInput(Age: Math.Round(a), Sex: sexCode, Weight: kg, Height: cm, Activity: factorText,
            TargetKg: tk, Conditions: conditionNames);
        var goal = _nutrition.HealthGoal(input, _nutrition.GoalFromTarget(kg, tk)) ?? "hold";
        var target = _nutrition.KcalTarget(input with { Goal = goal });

        // upsert
        var profile = await _db.UserProfiles
            .Include(p => p.HealthConditions)
            .Include(p => p.Allergies)
            .FirstOrDefaultAsync(p => p.UserId == me.Id);
        if (profile == null)
        {
            profile = new UserProfile { UserId = me.Id };
            _db.UserProfiles.Add(profile);
        }

        profile.Age = (int)Math.Round(a);
        profile.Sex = ProfileMapper.SexToDb(sexCode);
        profile.HeightCm = (decimal)cm;
        profile.WeightKg = (decimal)kg;
        profile.TargetKg = (decimal)tk;
        profile.ActivityLevelId = level.ActivityLevelId;
        profile.DailyBudget = Math.Round((decimal)budget, 2);
        profile.CalorieGoal = ProfileMapper.GoalToDb(goal);
        profile.CalorieTarget = target;
        profile.ClinicAccess = req.Consent;
        profile.StudyConsent = req.Study;

        foreach (var old in profile.HealthConditions.Where(c => !conditionIds.Contains(c.ConditionId)).ToList())
        {
            _db.UserHealthConditions.Remove(old);
        }
        foreach (var id in conditionIds)
        {
            if (!profile.HealthConditions.Any(c => c.ConditionId == id))
            {
                profile.HealthConditions.Add(new UserHealthCondition { ConditionId = id });
            }
        }
        foreach (var old in profile.Allergies.Where(x => !allergyIds.Contains(x.AllergyId)).ToList())
        {
            _db.UserAllergies.Remove(old);
        }
        foreach (var id in allergyIds)
        {
            if (!profile.Allergies.Any(x => x.AllergyId == id))
            {
                profile.Allergies.Add(new UserAllergy { AllergyId = id });
            }
        }

        // A saved profile can change the targets, budget or allergies: the planner builds a new week next time.
        var activePlans = await _db.MealPlans.Where(x => x.UserId == me.Id && x.Status == "Active").ToListAsync();
        foreach (var plan in activePlans)
        {
            plan.Status = "Archived";
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Json(ProfileResult.Fail(GenericMessage));
        }

        var dto = ProfileMapper.ToDto(profile, level, conditionNames, allergyNames);
        // the page keeps the unit it was showing
        dto.WeightUnit = wUnit;
        dto.HeightUnit = hUnit;
        return Json(ProfileResult.Success("Profile saved.", dto));
    }
}
