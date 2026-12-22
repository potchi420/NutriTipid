using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// The 7 day plan in the database. Loads the profile, the board and the allergy names, hands them to PlannerEngine,
/// and stores the result in MealPlan, MealPlanDetail and SwapHistory.
///
/// Storage: a rice meal is two detail rows (Plain rice with Servings = cups, and the dish), packed-from-home slots
/// have no row (FoodId is required), and a stored plan that no longer fits the board (dish off, price changed, new
/// allergy) or whose week has ended counts as no plan, so the page generates a new one.
/// </summary>
public class PlannerService
{
    private const string ActiveStatus = "Active";
    private const string ArchivedStatus = "Archived";
    private const int ReasonLength = 200;
    private const string GoneMessage = "That dish is no longer on the board.";
    private const string NoPlanMessage = "Your plan changed. Reload the page to see the new one.";

    private readonly AppDbContext _db;
    private readonly FoodBoardService _board;
    private readonly NutritionService _nutrition;

    public PlannerService(AppDbContext db, FoodBoardService board, NutritionService nutrition)
    {
        _db = db;
        _board = board;
        _nutrition = nutrition;
    }

    private sealed record Loaded(PlannerEngine Engine, PdriRefs Refs);

    private sealed record Restored(List<PlannerRow>[] Week, bool[] FromHome);

    // ---------- reads ----------

    /// <summary>The active plan in the page's shape, null when there is none that still fits.</summary>
    public async Task<WeekDto?> GetCurrentAsync(int userId, PlannerRequest req)
    {
        var plan = await ActivePlanAsync(userId, false);
        if (plan == null) return null;
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded.Engine);
        return restored == null ? null : ToDto(plan, loaded, restored);
    }

    /// <summary>The stored plan for the "nutritipid-week" mirror. Never generates or changes anything.</summary>
    public async Task<PlanViewDto?> GetPlanViewAsync(int userId)
    {
        var plan = await ActivePlanAsync(userId, false);
        if (plan == null) return null;
        var loaded = await LoadAsync(userId, new PlannerRequest(), plan);
        var restored = Restore(plan, loaded.Engine);
        if (restored == null) return null;
        return new PlanViewDto
        {
            PlanId = plan.PlanId,
            StartDate = Iso(plan.StartDate),
            EndDate = Iso(plan.EndDate),
            Rows = restored.Week.Select((rows, i) => rows.Select(r => new PlanViewRow
            {
                Day = PlannerEngine.Days[i],
                Slot = r.Slot,
                Dish = r.Meal.Base?.Name ?? r.Meal.Name,
                Meal = r.Meal.Name,
                Price = r.Meal.Price,
                Kcal = r.Meal.N.Kcal,
                Protein = r.Meal.N.Protein,
                Carbs = r.Meal.N.Carbs,
                Fat = r.Meal.N.Fat,
                Sodium = r.Meal.N.Sodium,
                Iron = r.Meal.N.Iron,
                VitA = r.Meal.N.VitA,
                VitC = r.Meal.N.VitC,
                Al = r.Meal.Al.ToList(),
                Packed = r.Packed,
                Cups = r.Meal.Cups,
                Assumed = r.Meal.Assumed,
                Dot = r.Meal.Dot,
                Color = r.Meal.Color,
                Ink = r.Meal.Ink,
            }).ToList()).ToList(),
        };
    }

    public async Task<SwapOptionsDto?> GetSwapOptionsAsync(int userId, int day, int slot, PlannerRequest req)
    {
        var plan = await ActivePlanAsync(userId, false);
        if (plan == null) return null;
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded.Engine);
        if (restored == null || !CanSwap(restored, day, slot)) return null;

        var used = plan.Details.Sum(d => d.Swaps.Count);
        return new SwapOptionsDto
        {
            Candidates = loaded.Engine.SwapCandidates(restored.Week, day, slot, restored.FromHome[day])
                .Select(c => new CandidateDto { Dish = ToMeal(c.Meal), Blocked = c.Blocked, Reason = c.Reason })
                .ToList(),
            Note = "Ranked by how much each one improves the day's nutrition for the money. Tap a name for the full nutrient list." +
                (used > 0 ? " " + used.ToString(CultureInfo.InvariantCulture) + " accepted this week." : string.Empty),
        };
    }

    // ---------- writes ----------

    /// <summary>Build a new week, archive the old active plan and save the new one.</summary>
    public async Task<ApiResult> GenerateAsync(int userId, GenerateRequest req)
    {
        var loaded = await LoadAsync(userId, req, null);
        var fromHome = req.FromHome != null && req.FromHome.Length == 7 ? req.FromHome.ToArray() : PlannerEngine.AllPacked();
        var week = loaded.Engine.BuildWeek(fromHome);

        var old = await _db.MealPlans.Where(p => p.UserId == userId && p.Status == ActiveStatus).ToListAsync();
        foreach (var p in old)
        {
            p.Status = ArchivedStatus;
        }

        var start = Monday(Today());
        var plan = new MealPlan
        {
            UserId = userId,
            StartDate = start,
            EndDate = start.AddDays(6),
            Status = ActiveStatus,
            CreatedAt = DateTime.UtcNow,
        };
        for (var i = 0; i < 7; i++)
        {
            AddDetails(plan, i, week[i]);
        }
        SetTotals(plan, loaded.Engine.Summarize(week, fromHome), out var summary);
        _db.MealPlans.Add(plan);

        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(string.Empty, ToDto(plan, loaded, new Restored(week, fromHome), summary));
    }

    /// <summary>Replace one meal. The dish must be on the board, fit the slot and carry none of the user's allergens.</summary>
    public async Task<ApiResult> SwapAsync(int userId, SwapRequest req)
    {
        var plan = await ActivePlanAsync(userId, true);
        if (plan == null) return ApiResult.Fail(NoPlanMessage);
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded.Engine);
        if (restored == null || !CanSwap(restored, req.Day, req.Slot)) return ApiResult.Fail(NoPlanMessage);

        var engine = loaded.Engine;
        var next = engine.FindMeal(req.Slot, req.FoodId, req.Cups);
        if (next == null) return ApiResult.Fail(GoneMessage);
        var conflicts = engine.ConflictsOf(next);
        if (conflicts.Count > 0) return ApiResult.Fail(_nutrition.AllergenReason(conflicts));

        var row = restored.Week[req.Day][req.Slot];
        var current = row.Meal;
        if (current.Name == next.Name)
        {
            return ApiResult.Success(string.Empty, ToDto(plan, loaded, restored));
        }

        var details = SlotDetails(plan, req.Day, req.Slot);
        var main = MainDetail(details, engine);
        if (main == null) return ApiResult.Fail(NoPlanMessage);
        var rice = details.FirstOrDefault(d => d != main);

        var mainPart = next.Main!;
        main.FoodId = mainPart.FoodId;
        main.Servings = 1m;
        main.Cost = (decimal)mainPart.Price;
        if (next.Cups > 0)
        {
            var ricePart = next.Parts[0];
            if (rice == null)
            {
                rice = new MealPlanDetail { PlanId = plan.PlanId, DayNo = main.DayNo, MealTypeId = main.MealTypeId };
                plan.Details.Add(rice);
            }
            rice.FoodId = ricePart.FoodId;
            rice.Servings = next.Cups;
            rice.Cost = (decimal)ricePart.Price;
        }
        else if (rice != null)
        {
            plan.Details.Remove(rice);
            _db.MealPlanDetails.Remove(rice);
        }

        var reason = engine.CompareText(current, next);
        var swap = new SwapHistory
        {
            UserId = userId,
            Detail = main,
            OriginalFoodId = current.Main!.FoodId,
            SuggestedFoodId = mainPart.FoodId,
            CostDiff = (decimal)(next.Price - current.Price),
            Reason = reason.Length > ReasonLength ? reason.Substring(0, ReasonLength) : reason,
            Accepted = true,
            CreatedAt = DateTime.UtcNow,
        };
        _db.SwapHistories.Add(swap);
        if (!main.Swaps.Contains(swap)) main.Swaps.Add(swap);

        await ClearConfirmationAsync(userId, plan, req.Day, req.Slot);

        row.Meal = next;
        row.Swapped = true;
        SetTotals(plan, engine.Summarize(restored.Week, restored.FromHome), out var summary);

        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(string.Empty, ToDto(plan, loaded, restored, summary));
    }

    /// <summary>"From home instead?" and "On campus today?": rebuild that one day around the rest of the week.</summary>
    public async Task<ApiResult> SetBreakfastAsync(int userId, BreakfastRequest req)
    {
        var plan = await ActivePlanAsync(userId, true);
        if (plan == null || req.Day < 0 || req.Day > 6) return ApiResult.Fail(NoPlanMessage);
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded.Engine);
        if (restored == null) return ApiResult.Fail(NoPlanMessage);

        restored.FromHome[req.Day] = req.FromHome;
        restored.Week[req.Day] = loaded.Engine.BuildDay(restored.Week, req.Day, req.FromHome);

        foreach (var old in plan.Details.Where(d => d.DayNo == req.Day + 1).ToList())
        {
            plan.Details.Remove(old);
            _db.MealPlanDetails.Remove(old);
        }
        AddDetails(plan, req.Day, restored.Week[req.Day]);
        await ClearConfirmationAsync(userId, plan, req.Day, 0);
        SetTotals(plan, loaded.Engine.Summarize(restored.Week, restored.FromHome), out var summary);

        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(string.Empty, ToDto(plan, loaded, restored, summary));
    }

    // ---------- loading ----------

    private async Task<Loaded> LoadAsync(int userId, PlannerRequest req, MealPlan? plan)
    {
        var profile = await _db.UserProfiles
            .AsNoTracking()
            .Include(p => p.ActivityLevel)
            .Include(p => p.HealthConditions).ThenInclude(c => c.Condition)
            .Include(p => p.Allergies).ThenInclude(a => a.Allergy)
            .FirstOrDefaultAsync(p => p.UserId == userId);
        var dto = profile == null ? null : ProfileMapper.ToDto(profile);
        var input = dto == null ? null : new ProfileInput(
            Age: dto.Age ?? double.NaN,
            Sex: dto.Sex,
            Weight: dto.Weight ?? double.NaN,
            Height: dto.Height ?? double.NaN,
            Activity: dto.Activity,
            Goal: req.Hold ? "hold" : dto.Goal,
            TargetKg: dto.TargetKg ?? double.NaN,
            Conditions: dto.Conditions,
            Allergies: dto.Allergies);
        var refs = _nutrition.Pdri(input);

        var foods = await _board.GetFoodsAsync();
        var dishes = PlannerDishes.Build(foods.Select(f => new PlannerDishSource(
            f.FoodId,
            f.Name,
            f.Category.Name,
            (double)f.Price,
            f.IsActive,
            f.Nutrients.ToDictionary(n => n.Nutrient.Code, n => (double)n.AmountPerServing),
            f.Allergens.OrderBy(a => a.AllergyId).Select(a => a.Allergy.Name).ToList())));
        var known = await _db.Allergies.AsNoTracking().OrderBy(a => a.AllergyId).Select(a => a.Name).ToListAsync();

        // A stored 3 cup meal means the plan was made with extra rice, even if this device has the box unticked.
        var extraRice = req.ExtraRice || (plan != null && plan.Details.Any(d => d.Servings >= 3m));
        var engine = new PlannerEngine(_nutrition, dishes, PlannerEngine.BudgetFor(dto?.Budget), refs, dto?.Allergies, known, extraRice);
        return new Loaded(engine, refs);
    }

    private async Task<MealPlan?> ActivePlanAsync(int userId, bool tracked)
    {
        IQueryable<MealPlan> query = _db.MealPlans.Include(p => p.Details).ThenInclude(d => d.Swaps);
        if (!tracked) query = query.AsNoTracking();
        return await query
            .Where(p => p.UserId == userId && p.Status == ActiveStatus)
            .OrderByDescending(p => p.PlanId)
            .FirstOrDefaultAsync();
    }

    /// <summary>A meal that changes is no longer the one the student confirmed: drop that record (saved with the plan).</summary>
    private async Task ClearConfirmationAsync(int userId, MealPlan plan, int day, int slot)
    {
        var date = plan.StartDate.AddDays(day);
        var rows = await _db.IntakeLogs.Where(l => l.UserId == userId && l.LogDate == date && l.PlanSlot == slot).ToListAsync();
        _db.IntakeLogs.RemoveRange(rows);
    }

    // ---------- rows and details ----------

    private static int MealTypeFor(int slot) => slot >= 3 ? 4 : slot + 1;

    private static List<MealPlanDetail> SlotDetails(MealPlan plan, int day, int slot)
    {
        var rows = plan.Details
            .Where(d => d.DayNo == day + 1 && d.MealTypeId == MealTypeFor(slot))
            .OrderBy(d => d.DetailId)
            .ToList();
        // two snacks share a meal type, each is its own slot
        return slot >= 3 ? rows.Skip(slot - 3).Take(1).ToList() : rows;
    }

    private static MealPlanDetail? MainDetail(List<MealPlanDetail> details, PlannerEngine engine)
    {
        if (details.Count < 2) return details.FirstOrDefault();
        return details.FirstOrDefault(d => d.FoodId != engine.RiceFoodId);
    }

    /// <summary>The week the detail rows describe, or null when the plan is over or no longer fits the board.</summary>
    private static Restored? Restore(MealPlan plan, PlannerEngine engine)
    {
        if (plan.EndDate < Today()) return null;
        var week = new List<PlannerRow>[7];
        var fromHome = PlannerEngine.AllPacked();
        for (var day = 0; day < 7; day++)
        {
            var rows = new List<PlannerRow>();
            for (var slot = 0; slot < 5; slot++)
            {
                var details = SlotDetails(plan, day, slot);
                PlannerMeal? meal;
                var swapped = false;
                if (details.Count == 0)
                {
                    if (slot == 4) break;
                    meal = slot == 0 ? engine.PackedBreakfast : engine.PackedMeal;
                }
                else
                {
                    var main = MainDetail(details, engine);
                    if (main == null) return null;
                    var rice = details.FirstOrDefault(d => d != main);
                    meal = engine.Compose(main.FoodId, rice == null ? 0 : (int)rice.Servings);
                    if (meal == null || !engine.Ok(meal)) return null;
                    // a price change on the board makes the stored week stale
                    if (main.Cost != (decimal)meal.Main!.Price) return null;
                    if (rice != null && rice.Cost != (decimal)meal.Parts[0].Price) return null;
                    swapped = main.Swaps.Count > 0;
                    if (slot == 0) fromHome[day] = false;
                }
                rows.Add(new PlannerRow { Slot = PlannerEngine.Meals[slot], Meal = meal, Packed = meal.Packed, Swapped = swapped });
            }
            week[day] = rows;
        }
        return new Restored(week, fromHome);
    }

    private static bool CanSwap(Restored r, int day, int slot)
    {
        return day >= 0 && day < 7 && slot > 0 && slot < r.Week[day].Count && !r.Week[day][slot].Packed;
    }

    private static void AddDetails(MealPlan plan, int day, List<PlannerRow> rows)
    {
        for (var slot = 0; slot < rows.Count; slot++)
        {
            var meal = rows[slot].Meal;
            if (meal.Packed) continue;
            for (var i = 0; i < meal.Parts.Count; i++)
            {
                var part = meal.Parts[i];
                var isRice = meal.Cups > 0 && i == 0;
                plan.Details.Add(new MealPlanDetail
                {
                    DayNo = day + 1,
                    MealTypeId = MealTypeFor(slot),
                    FoodId = part.FoodId,
                    Servings = isRice ? meal.Cups : 1m,
                    Cost = (decimal)part.Price,
                });
            }
        }
    }

    private static void SetTotals(MealPlan plan, PlannerSummary computed, out PlannerSummary summary)
    {
        summary = computed;
        plan.TotalCost = (decimal)computed.WeekCost;
        plan.AvgFnriScore = Math.Clamp(Math.Round((decimal)(computed.WeekFnriSum / 7), 2), 0m, 100m);
    }

    // ---------- shapes ----------

    private static WeekDto ToDto(MealPlan plan, Loaded loaded, Restored restored, PlannerSummary? summary = null)
    {
        var s = summary ?? loaded.Engine.Summarize(restored.Week, restored.FromHome);
        var r = loaded.Refs;
        return new WeekDto
        {
            PlanId = plan.PlanId,
            StartDate = Iso(plan.StartDate),
            EndDate = Iso(plan.EndDate),
            Budget = loaded.Engine.Budget,
            ExtraRice = loaded.Engine.ExtraRice,
            Refs = new RefsDto
            {
                Kcal = r.Kcal,
                Protein = r.Protein,
                VitA = r.VitA,
                VitC = r.VitC,
                Iron = r.Iron,
                SodiumLimit = r.SodiumLimit,
                Hypertension = r.Hypertension,
                Amdr = new AmdrDto
                {
                    Protein = new[] { r.Amdr.Protein.Min, r.Amdr.Protein.Max },
                    Fat = new[] { r.Amdr.Fat.Min, r.Amdr.Fat.Max },
                    Carb = new[] { r.Amdr.Carb.Min, r.Amdr.Carb.Max },
                },
            },
            Days = restored.Week.Select(rows => rows.Select(x => new RowDto
            {
                Slot = x.Slot,
                Packed = x.Packed,
                Swapped = x.Swapped,
                Dish = ToMeal(x.Meal),
            }).ToList()).ToList(),
            FromHome = restored.FromHome.ToArray(),
            SwapsUsed = plan.Details.Sum(d => d.Swaps.Count),
            Messages = new WeekMessagesDto
            {
                Packed = s.PackedNote,
                Cover = s.CoverNote,
                FnriScore = s.FnriScore,
                FnriWeak = s.FnriWeak,
            },
            Boost = s.Boost == null ? null : new BoostDto
            {
                Key = s.Boost.Key,
                Title = s.Boost.Title,
                Sub = s.Boost.Sub,
                Items = s.Boost.Items.Select(ToMeal).ToList(),
            },
        };
    }

    private static MealDto ToMeal(PlannerMeal m)
    {
        return new MealDto
        {
            FoodId = m.Main?.FoodId ?? 0,
            Cups = m.Cups,
            Name = m.Name,
            Price = m.Price,
            Kcal = m.N.Kcal,
            Protein = m.N.Protein,
            Carbs = m.N.Carbs,
            Fat = m.N.Fat,
            Sodium = m.N.Sodium,
            Iron = m.N.Iron,
            VitA = m.N.VitA,
            VitC = m.N.VitC,
            Al = m.Al.ToList(),
            Dot = m.Dot,
            Color = m.Color,
            Ink = m.Ink,
            Img = m.Img,
            Base = m.Base == null ? null : new BaseDto { Name = m.Base.Name },
            Parts = m.Parts.Select(p => new PartDto
            {
                Name = p.Name,
                Price = p.Price,
                Kcal = p.N.Kcal,
                Serving = p.Serving,
                Grams = p.Grams,
                Method = p.Method,
                SourceIds = p.SourceIds,
                Note = p.Note,
            }).ToList(),
            Packed = m.Packed,
            Empty = m.Empty,
            Assumed = m.Assumed,
        };
    }

    // ---------- plumbing ----------

    /// <summary>Today in the Philippines (UTC+8, no daylight saving).</summary>
    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(8));

    private static DateOnly Monday(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task<bool> TrySaveAsync()
    {
        try
        {
            await _db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }
}
