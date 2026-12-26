using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Data.Seed;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// The 7 day plan in the database. Loads the profile, the board and the allergy names, hands them to PlannerEngine,
/// and stores the result in MealPlan, MealPlanDetail and SwapHistory.
///
/// Storage: a rice meal is two detail rows (Plain rice with Servings = cups, and the dish), packed-from-home slots
/// have no row (FoodId is required), and a stored plan that no longer fits the board (dish off, price changed, new
/// allergy) counts as no plan, so the page generates a new one. Meals of past days and confirmed meals are history:
/// they are never checked against the board and never replaced. Kept meals survive a rebuild too, as long as they
/// still fit. There is one active plan per week, this week's and optionally next week's.
/// </summary>
public class PlannerService
{
    private const string ActiveStatus = "Active";
    private const string ArchivedStatus = "Archived";
    private const int ReasonLength = 200;
    /// <summary>Score penalties for dishes of the week before, of two weeks before, and of the version being replaced.</summary>
    private const double LastWeekPen = 0.5;
    private const double TwoWeeksPen = 0.25;
    private static readonly double[] ReplacedPen = { 1.5, 1.0, 0.5 };
    private const string RiceMessage = "Plain rice is part of every ulam meal, so it cannot be hidden.";
    private static readonly int PlainRiceId = FoodSeed.FoodItems.First(f => f.Name == PlannerDishes.PlainRice).FoodId;
    private const int MaxTodayBudget = 1000;
    public const string MilpSolver = "MILP";
    public const string LocalSolver = "Local";
    /// <summary>Swaps offered, best first (paper, Module 5).</summary>
    private const int SwapCount = 5;
    private const string LockedMessage = "That meal is already in the past or marked as eaten.";
    private const string GoneMessage = "That dish is no longer on the board.";
    private const string NoPlanMessage = "Your plan changed. Reload the page to see the new one.";

    private readonly AppDbContext _db;
    private readonly FoodBoardService _board;
    private readonly NutritionService _nutrition;

    private readonly OptimizerClient _optimizer;
    private readonly ILogger<PlannerService> _logger;

    public PlannerService(AppDbContext db, FoodBoardService board, NutritionService nutrition, OptimizerClient optimizer,
        ILogger<PlannerService> logger)
    {
        _optimizer = optimizer;
        _logger = logger;
        _db = db;
        _board = board;
        _nutrition = nutrition;
    }

    private sealed record Loaded(PlannerEngine Engine, PdriRefs Refs, HashSet<(int Day, int Slot)> Confirmed, List<HiddenDto> Hidden);

    private sealed record Restored(List<PlannerRow>[] Week, bool[] FromHome);

    // ---------- reads ----------

    /// <summary>The active plan in the page's shape, null when there is none that still fits.</summary>
    public async Task<WeekDto?> GetCurrentAsync(int userId, PlannerRequest req)
    {
        var plan = await ActivePlanAsync(userId, false, StartOf(req));
        if (plan == null) return null;
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
        return restored == null ? null : ToDto(plan, loaded, restored);
    }

    /// <summary>The stored plan for the "nutritipid-week" mirror. Never generates or changes anything.</summary>
    public async Task<PlanViewDto?> GetPlanViewAsync(int userId)
    {
        var req = new PlannerRequest();
        var plan = await ActivePlanAsync(userId, false, StartOf(req));
        if (plan == null) return null;
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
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
        var plan = await ActivePlanAsync(userId, false, StartOf(req));
        if (plan == null) return null;
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
        if (restored == null || !CanSwap(restored, day, slot)) return null;

        var used = plan.Details.Sum(d => d.Swaps.Count);
        var home = restored.FromHome[day];
        var ranked = await _optimizer.RankAsync(loaded.Engine.RankSwap(restored.Week, day, slot, home, await LikedAsync(userId), SwapCount));
        return new SwapOptionsDto
        {
            Candidates = loaded.Engine.SwapCandidates(restored.Week, day, slot, home, SwapCount, ranked)
                .Select(c => new CandidateDto { Dish = ToMeal(c.Meal), Blocked = c.Blocked, Reason = c.Reason })
                .ToList(),
            Note = (ranked != null
                    ? "Ranked by the day's nutrition for the money, then by how close it is to this meal and to what you usually eat."
                    : "Ranked by how much each one improves the day's nutrition for the money.") + " Tap a name for the full nutrient list." +
                (used > 0 ? " " + used.ToString(CultureInfo.InvariantCulture) + " accepted this week." : string.Empty),
        };
    }

    /// <summary>What the ranker takes as the student's taste: dishes eaten or swapped to in the last 60 days.</summary>
    private async Task<List<int>> LikedAsync(int userId)
    {
        var day = Today().AddDays(-60);
        var since = DateTime.UtcNow.AddDays(-60);
        var eaten = await _db.IntakeLogs.AsNoTracking().Where(l => l.UserId == userId && l.LogDate >= day)
            .Select(l => l.FoodId).Distinct().ToListAsync();
        var swapped = await _db.SwapHistories.AsNoTracking().Where(x => x.UserId == userId && x.Accepted && x.CreatedAt >= since)
            .Select(x => x.SuggestedFoodId).Distinct().ToListAsync();
        return eaten.Union(swapped).ToList();
    }

    // ---------- writes ----------

    /// <summary>
    /// Build the week and save it as the active plan, archiving the version it replaces. Past days, confirmed meals and
    /// kept meals carry over from that version (whatever its status, so a saved profile does not wipe them). With
    /// Fresh the dishes being replaced are marked down, so "Rebuild" gives something else.
    /// </summary>
    public async Task<ApiResult> GenerateAsync(int userId, GenerateRequest req)
    {
        var start = StartOf(req);
        var versions = await _db.MealPlans.Include(p => p.Details).ThenInclude(d => d.Swaps)
            .Where(p => p.UserId == userId && p.StartDate == start)
            .OrderByDescending(p => p.PlanId)
            .Take(req.Fresh ? ReplacedPen.Length : 1)
            .ToListAsync();
        var prev = versions.FirstOrDefault();
        var loaded = await LoadAsync(userId, req, req.Fresh ? prev : null, versions);
        var engine = loaded.Engine;
        var before = prev == null ? null : ReadWeek(prev, loaded);

        var fromHome = req.FromHome != null && req.FromHome.Length == 7 ? req.FromHome.ToArray()
            : before?.FromHome ?? PlannerEngine.AllPacked();
        var stay = new PlannerMeal?[7][];
        for (var day = 0; day < 7; day++)
        {
            stay[day] = new PlannerMeal?[5];
            if (before == null) continue;
            if (IsPast(start, day)) fromHome[day] = before.FromHome[day];
            StayingMeals(before.Week[day], IsPast(start, day), engine, day).CopyTo(stay[day], 0);
            // a campus breakfast that stays keeps the day's setting
            if (stay[day][0] != null) fromHome[day] = before.FromHome[day];
        }
        // the Flask optimizer first, the C# planner when it is off or its answer breaks a rule
        var answer = stay.Any(d => d.Take(4).Any(m => m == null)) ? await _optimizer.OptimizeAsync(engine.OptimizeWeek(stay, fromHome)) : null;
        var solved = engine.ReadWeek(answer, stay);
        if (answer != null && solved == null) _logger.LogWarning("The optimizer's week broke a rule, the C# planner built it instead.");
        var week = solved ?? engine.Rebuild(stay, fromHome);

        var thisWeek = Monday(Today());
        var old = await _db.MealPlans
            .Where(p => p.UserId == userId && p.Status == ActiveStatus && (p.StartDate == start || p.EndDate < thisWeek))
            .ToListAsync();
        foreach (var p in old)
        {
            p.Status = ArchivedStatus;
        }

        var plan = new MealPlan
        {
            UserId = userId,
            StartDate = start,
            EndDate = start.AddDays(6),
            Status = ActiveStatus,
            CreatedAt = DateTime.UtcNow,
            ExtraRice = engine.ExtraRice,
            Solver = solved != null ? MilpSolver : LocalSolver,
            SolveMs = solved != null ? answer!.Ms : null,
        };
        for (var day = 0; day < 7; day++)
        {
            for (var slot = 0; slot < week[day].Count; slot++)
            {
                var row = week[day][slot];
                var from = row.Packed || before == null ? -1 : before.Week[day].FindIndex(r => ReferenceEquals(r.Meal, row.Meal));
                if (from >= 0)
                {
                    var source = before!.Week[day][from];
                    row.Kept = source.Kept;
                    row.Confirmed = source.Confirmed;
                    row.Swapped = source.Swapped;
                    if (row.Confirmed && from != slot) await MoveRecordAsync(userId, start.AddDays(day), from, slot);
                }
                else if (row.Packed && loaded.Confirmed.Contains((day, slot)))
                {
                    row.Confirmed = true;
                }
                AddDetails(plan, day, slot, row);
                if (row.Swapped && prev != null) MoveSwaps(prev, plan, day, from, slot, engine);
            }
        }
        SetTotals(plan, engine.Summarize(week, fromHome), out var summary);
        _db.MealPlans.Add(plan);

        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(string.Empty, ToDto(plan, loaded, new Restored(week, fromHome), summary));
    }

    /// <summary>
    /// The meals of a day a rebuild leaves alone, null for the free slots. When the kept meals of an open day cost more
    /// than the (new) budget, the dearest ones are let go first.
    /// </summary>
    private static PlannerMeal?[] StayingMeals(List<PlannerRow> rows, bool past, PlannerEngine engine, int day)
    {
        var stay = new PlannerMeal?[5];
        for (var slot = 0; slot < rows.Count; slot++)
        {
            var r = rows[slot];
            if (past || r.Confirmed) stay[slot] = r.Meal;
            else if (r.Kept && Fits(r.Meal, engine, day)) stay[slot] = r.Meal;
        }
        if (past) return stay;
        while (stay.Sum(m => m?.Price ?? 0) > engine.BudgetOn(day))
        {
            var dearest = Enumerable.Range(0, rows.Count).Where(i => stay[i] != null && !rows[i].Confirmed)
                .OrderByDescending(i => stay[i]!.Price).Cast<int?>().FirstOrDefault();
            if (dearest == null) break;
            stay[dearest.Value] = null;
        }
        // the first snack slot is never empty before a second snack that stays
        if (stay[4] != null && stay[3] == null && rows.Count > 4 && !rows[4].Confirmed)
        {
            stay[3] = stay[4];
            stay[4] = null;
        }
        return stay;
    }

    /// <summary>On the board, not hidden, not sold out that day and free of the student's allergens.</summary>
    private static bool Fits(PlannerMeal meal, PlannerEngine engine, int day)
    {
        return meal.Main != null && !engine.IsLeftOutFood(meal.Main.FoodId) && !engine.IsUnavailable(day, meal.Main.FoodId) && meal.Parts.All(p => engine.IsLive(p.FoodId)) && engine.Ok(meal);
    }

    /// <summary>Replace one meal. The dish must be on the board, fit the slot and carry none of the user's allergens.</summary>
    public async Task<ApiResult> SwapAsync(int userId, SwapRequest req)
    {
        var plan = await ActivePlanAsync(userId, true, StartOf(req));
        if (plan == null) return ApiResult.Fail(NoPlanMessage);
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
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

        var main = WriteMeal(plan, req.Day, req.Slot, next, engine);
        // a meal the student picked stays when the week is rebuilt
        main.Kept = true;

        var reason = engine.CompareText(current, next);
        var swap = new SwapHistory
        {
            UserId = userId,
            Detail = main,
            OriginalFoodId = current.Main!.FoodId,
            SuggestedFoodId = main.FoodId,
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
        row.Kept = true;
        row.Confirmed = false;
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
        var plan = await ActivePlanAsync(userId, true, StartOf(req));
        if (plan == null || req.Day < 0 || req.Day > 6) return ApiResult.Fail(NoPlanMessage);
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
        if (restored == null) return ApiResult.Fail(NoPlanMessage);

        restored.FromHome[req.Day] = req.FromHome;
        var stay = StayingMeals(restored.Week[req.Day], IsPast(plan.StartDate, req.Day), loaded.Engine, req.Day);
        stay[0] = null;
        await RefillDayAsync(userId, plan, loaded, restored, req.Day, stay);
        await ClearConfirmationAsync(userId, plan, req.Day, 0);
        restored.Week[req.Day][0].Confirmed = false;
        return await SavedAsync(plan, loaded, restored);
    }

    /// <summary>Keep a meal when the week is rebuilt, or let it go again.</summary>
    public async Task<ApiResult> KeepAsync(int userId, KeepRequest req)
    {
        var plan = await ActivePlanAsync(userId, true, StartOf(req));
        if (plan == null) return ApiResult.Fail(NoPlanMessage);
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
        if (restored == null || req.Day < 0 || req.Day > 6 || req.Slot < 0 || req.Slot >= restored.Week[req.Day].Count
            || restored.Week[req.Day][req.Slot].Packed)
        {
            return ApiResult.Fail(NoPlanMessage);
        }
        var row = restored.Week[req.Day][req.Slot];
        if (IsPast(plan.StartDate, req.Day) || row.Confirmed) return ApiResult.Fail(LockedMessage);
        var main = MainDetail(SlotDetails(plan, req.Day, req.Slot), loaded.Engine);
        if (main == null) return ApiResult.Fail(NoPlanMessage);
        main.Kept = req.Keep;
        row.Kept = req.Keep;
        return await SavedAsync(plan, loaded, restored);
    }

    /// <summary>
    /// Hide a dish or show it again. Hiding also replaces it in the meals still to come, this week and next week, even
    /// where it was kept. Answers with the requested week, or no data when that week has no plan that fits.
    /// </summary>
    public async Task<ApiResult> HideAsync(int userId, HideRequest req)
    {
        var food = await _db.FoodItems.AsNoTracking().FirstOrDefaultAsync(f => f.FoodId == req.FoodId && f.OwnerUserId == null);
        if (food == null) return ApiResult.Fail(GoneMessage);
        if (req.Hide && food.FoodId == PlainRiceId) return ApiResult.Fail(RiceMessage);
        var row = await _db.UserHiddenFoods.FirstOrDefaultAsync(h => h.UserId == userId && h.FoodId == req.FoodId);
        if (req.Hide && row == null)
        {
            _db.UserHiddenFoods.Add(new UserHiddenFood { UserId = userId, FoodId = req.FoodId });
        }
        else if (!req.Hide && row != null)
        {
            _db.UserHiddenFoods.Remove(row);
        }
        if (!await TrySaveAsync()) return ApiResult.Fail(FoodBoardService.GenericMessage);

        WeekDto? shown = null;
        foreach (var next in new[] { false, true })
        {
            var week = new PlannerRequest { ExtraRice = req.ExtraRice, Hold = req.Hold, Next = next };
            if (!req.Hide && next != req.Next) continue;
            var plan = await ActivePlanAsync(userId, true, StartOf(week));
            if (plan == null) continue;
            var loaded = await LoadAsync(userId, week, plan);
            var restored = Restore(plan, loaded);
            if (restored == null) continue;
            for (var day = 0; req.Hide && day < 7; day++)
            {
                if (IsPast(plan.StartDate, day)) continue;
                var rows = restored.Week[day];
                if (!rows.Any(r => !r.Confirmed && r.Meal.Main?.FoodId == req.FoodId)) continue;
                var stay = new PlannerMeal?[5];
                for (var slot = 0; slot < rows.Count; slot++)
                {
                    if (rows[slot].Confirmed || rows[slot].Meal.Main?.FoodId != req.FoodId) stay[slot] = rows[slot].Meal;
                }
                await RefillDayAsync(userId, plan, loaded, restored, day, stay);
            }
            var saved = await SavedAsync(plan, loaded, restored);
            if (!saved.Ok) return saved;
            if (next == req.Next) shown = (WeekDto?)saved.Data;
        }
        return ApiResult.Success(string.Empty, shown);
    }

    /// <summary>
    /// "I only have this much today": refit the chosen meals of today that are not eaten yet. The money is for those
    /// meals only, so the stored day budget is that amount plus what today's other meals cost. Without an amount the day
    /// goes back to the usual budget.
    /// </summary>
    public async Task<ApiResult> SetTodayBudgetAsync(int userId, TodayBudgetRequest req)
    {
        req.Next = false;
        if (req.Amount is { } typed && (double.IsNaN(typed) || typed < 0 || typed > MaxTodayBudget))
        {
            return ApiResult.Fail("Use an amount from P0 to P" + MaxTodayBudget + ".", "amount");
        }
        var plan = await ActivePlanAsync(userId, true, StartOf(req));
        if (plan == null) return ApiResult.Fail(NoPlanMessage);
        var today = Today();
        var day = today.DayNumber - plan.StartDate.DayNumber;
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
        if (restored == null) return ApiResult.Fail(NoPlanMessage);

        // slot 3 stands for both snacks
        var rows = restored.Week[day];
        var picked = Enumerable.Range(0, 5)
            .Where(s => (req.Slots == null || req.Slots.Contains(Math.Min(s, 3))) && (s >= rows.Count || !rows[s].Confirmed))
            .Where(s => s > 0 || !rows[0].Packed)
            .ToHashSet();
        if (!picked.Any(s => s < 4))
        {
            return ApiResult.Fail(rows.All(r => r.Confirmed) ? "Today's meals are all marked as eaten." : "Pick at least one meal.", "slots");
        }

        var row = await _db.DayBudgets.FirstOrDefaultAsync(b => b.UserId == userId && b.BudgetDate == today);
        if (req.Amount is { } amount)
        {
            if (row == null)
            {
                row = new DayBudget { UserId = userId, BudgetDate = today };
                _db.DayBudgets.Add(row);
            }
            row.Amount = (decimal)(Math.Floor(amount) + rows.Where((_, s) => !picked.Contains(s)).Sum(r => r.Meal.Price));
        }
        else if (row != null)
        {
            _db.DayBudgets.Remove(row);
        }
        if (!await TrySaveAsync()) return ApiResult.Fail(FoodBoardService.GenericMessage);

        loaded = await LoadAsync(userId, req, plan);
        restored = Restore(plan, loaded);
        if (restored == null) return ApiResult.Fail(NoPlanMessage);
        rows = restored.Week[day];
        var stay = new PlannerMeal?[5];
        for (var slot = 0; slot < rows.Count; slot++)
        {
            if (!picked.Contains(slot) || (rows[slot].Kept && Fits(rows[slot].Meal, loaded.Engine, day))) stay[slot] = rows[slot].Meal;
        }
        // kept meals the money cannot cover are let go, the dearest first
        while (stay.Sum(m => m?.Price ?? 0) > loaded.Engine.BudgetOn(day))
        {
            var dearest = picked.Where(s => stay[s] != null).OrderByDescending(s => stay[s]!.Price).Cast<int?>().FirstOrDefault();
            if (dearest == null) break;
            stay[dearest.Value] = null;
        }
        await RefillDayAsync(userId, plan, loaded, restored, day, stay, !picked.Contains(3));
        return await SavedAsync(plan, loaded, restored);
    }

    /// <summary>
    /// A dish the student could not buy today: note it for the admin and replace it in today's meals that are not eaten
    /// yet, kept ones too. Other days stay as they are.
    /// </summary>
    public async Task<ApiResult> ReportUnavailableAsync(int userId, UnavailableRequest req)
    {
        req.Next = false;
        var plan = await ActivePlanAsync(userId, true, StartOf(req));
        if (plan == null) return ApiResult.Fail(NoPlanMessage);
        var today = Today();
        var day = today.DayNumber - plan.StartDate.DayNumber;
        var loaded = await LoadAsync(userId, req, plan);
        var restored = Restore(plan, loaded);
        if (restored == null) return ApiResult.Fail(NoPlanMessage);
        bool Hit(PlannerRow r) => !r.Confirmed && r.Meal.Main?.FoodId == req.FoodId;
        if (!restored.Week[day].Any(Hit)) return ApiResult.Fail("That dish is not in today's meals.");

        if (!await _db.DishReports.AnyAsync(x => x.UserId == userId && x.FoodId == req.FoodId && x.ReportDate == today))
        {
            _db.DishReports.Add(new DishReport { UserId = userId, FoodId = req.FoodId, ReportDate = today });
            if (!await TrySaveAsync()) return ApiResult.Fail(FoodBoardService.GenericMessage);
        }

        loaded = await LoadAsync(userId, req, plan);
        restored = Restore(plan, loaded);
        if (restored == null) return ApiResult.Fail(NoPlanMessage);
        var rows = restored.Week[day];
        var gone = rows.FindIndex(Hit);
        var name = rows[gone].Meal.Base?.Name ?? rows[gone].Meal.Name;
        var stay = new PlannerMeal?[5];
        for (var slot = 0; slot < rows.Count; slot++)
        {
            if (!Hit(rows[slot])) stay[slot] = rows[slot].Meal;
        }
        await RefillDayAsync(userId, plan, loaded, restored, day, stay, rows.Count < 5);
        var saved = await SavedAsync(plan, loaded, restored);
        if (saved.Ok)
        {
            var now = restored.Week[day][Math.Min(gone, restored.Week[day].Count - 1)].Meal;
            saved.Message = name + " is out for today" + (now.Packed ? ", and nothing else fits your budget. " : ", you have " + now.Name + " instead. ")
                + "The admin was told.";
        }
        return saved;
    }

    /// <summary>Rebuild one day around the meals in stay and write the changed slots back to the plan (not saved yet).</summary>
    private async Task RefillDayAsync(int userId, MealPlan plan, Loaded loaded, Restored restored, int day, PlannerMeal?[] stay,
        bool oneSnack = false)
    {
        var before = restored.Week[day];
        var home = restored.FromHome[day];
        var answer = await _optimizer.OptimizeAsync(loaded.Engine.OptimizeOneDay(restored.Week, day, home, stay, oneSnack));
        var rows = loaded.Engine.ReadOneDay(answer, restored.Week, day, stay)
            ?? loaded.Engine.RebuildDay(restored.Week, day, home, stay, oneSnack);
        // snacks are told apart by row order only, so they are written in slot order over the rows already there
        for (var slot = rows.Count; slot < before.Count; slot++) RemoveSlot(plan, day, rows.Count, loaded.Engine);
        for (var slot = 0; slot < rows.Count; slot++)
        {
            var row = rows[slot];
            var from = before.FindIndex(r => ReferenceEquals(r.Meal, row.Meal) && !r.Meal.Packed);
            if (from >= 0)
            {
                row.Kept = before[from].Kept;
                row.Swapped = from == slot && before[from].Swapped;
                row.Confirmed = before[from].Confirmed;
            }
            else if (slot < before.Count && before[slot].Packed && row.Packed)
            {
                row.Confirmed = before[slot].Confirmed;
            }
            if (from == slot) continue;
            if (row.Packed)
            {
                RemoveSlot(plan, day, slot, loaded.Engine);
                continue;
            }
            var main = WriteMeal(plan, day, slot, row.Meal, loaded.Engine);
            main.Kept = row.Kept;
            foreach (var swap in main.Swaps.ToList()) main.Swaps.Remove(swap);
            // the second snack moved up, its record moves with it
            if (from >= 0 && row.Confirmed) await MoveRecordAsync(userId, plan.StartDate.AddDays(day), from, slot);
        }
        restored.Week[day] = rows;
    }

    /// <summary>A confirmed meal that changes slot takes its record along (saved with the plan).</summary>
    private async Task MoveRecordAsync(int userId, DateOnly date, int from, int to)
    {
        var logs = await _db.IntakeLogs.Where(l => l.UserId == userId && l.LogDate == date && l.PlanSlot == from).ToListAsync();
        foreach (var log in logs) log.PlanSlot = to;
    }

    private async Task<ApiResult> SavedAsync(MealPlan plan, Loaded loaded, Restored restored)
    {
        SetTotals(plan, loaded.Engine.Summarize(restored.Week, restored.FromHome), out var summary);
        return await TrySaveAsync()
            ? ApiResult.Success(string.Empty, ToDto(plan, loaded, restored, summary))
            : ApiResult.Fail(FoodBoardService.GenericMessage);
    }

    // ---------- loading ----------

    private async Task<Loaded> LoadAsync(int userId, PlannerRequest req, MealPlan? plan, List<MealPlan>? replaced = null)
    {
        var start = StartOf(req);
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
            f.Allergens.OrderBy(a => a.AllergyId).Select(a => a.Allergy.Name).ToList(),
            f.SoldAt,
            f.ServingDescription ?? string.Empty,
            (double)f.ServingGrams)));
        var known = await _db.Allergies.AsNoTracking().OrderBy(a => a.AllergyId).Select(a => a.Name).ToListAsync();

        var hidden = await _db.UserHiddenFoods.AsNoTracking().Where(h => h.UserId == userId)
            .OrderBy(h => h.Food.Name)
            .Select(h => new HiddenDto { FoodId = h.FoodId, Name = h.Food.Name })
            .ToListAsync();
        var end = start.AddDays(6);
        var confirmed = await _db.IntakeLogs.AsNoTracking()
            .Where(l => l.UserId == userId && l.PlanSlot != null && l.LogDate >= start && l.LogDate <= end)
            .Select(l => new { l.LogDate, Slot = l.PlanSlot!.Value })
            .ToListAsync();

        var dayBudgets = await _db.DayBudgets.AsNoTracking()
            .Where(b => b.UserId == userId && b.BudgetDate >= start && b.BudgetDate <= end)
            .ToListAsync();
        var reports = await _db.DishReports.AsNoTracking()
            .Where(x => x.UserId == userId && x.ReportDate >= start && x.ReportDate <= end)
            .ToListAsync();

        var extraRice = req.ExtraRice || (plan != null && plan.ExtraRice);
        var options = new PlannerOptions
        {
            Hidden = hidden.Select(h => h.FoodId).ToList(),
            Recent = await RecentAsync(userId, start, req is GenerateRequest { Fresh: true } ? replaced : null),
            DayBudgets = dayBudgets.ToDictionary(b => b.BudgetDate.DayNumber - start.DayNumber, b => (double)b.Amount),
            Unavailable = reports.GroupBy(x => x.ReportDate.DayNumber - start.DayNumber)
                .ToDictionary(g => g.Key, g => g.Select(x => x.FoodId).ToHashSet()),
        };
        var engine = new PlannerEngine(_nutrition, dishes, PlannerEngine.BudgetFor(dto?.Budget), refs, dto?.Allergies, known, extraRice, options);
        return new Loaded(engine, refs, confirmed.Select(c => (c.LogDate.DayNumber - start.DayNumber, c.Slot)).ToHashSet(), hidden);
    }

    /// <summary>FoodId to penalty for the plans of the two weeks before, and for the versions a fresh rebuild replaces.</summary>
    private async Task<Dictionary<int, double>> RecentAsync(int userId, DateOnly start, List<MealPlan>? replaced)
    {
        DateOnly last = start.AddDays(-7), before = start.AddDays(-14);
        var rows = await _db.MealPlans.AsNoTracking().Include(p => p.Details)
            .Where(p => p.UserId == userId && (p.StartDate == last || p.StartDate == before))
            .OrderByDescending(p => p.PlanId)
            .ToListAsync();
        var pen = new Dictionary<int, double>();
        void Add(MealPlan? plan, double weight)
        {
            foreach (var id in plan?.Details.Select(d => d.FoodId).Distinct() ?? Array.Empty<int>())
            {
                pen[id] = Math.Max(pen.TryGetValue(id, out var v) ? v : 0, weight);
            }
        }
        Add(rows.FirstOrDefault(p => p.StartDate == last), LastWeekPen);
        Add(rows.FirstOrDefault(p => p.StartDate == before), TwoWeeksPen);
        for (var i = 0; replaced != null && i < replaced.Count; i++) Add(replaced[i], ReplacedPen[i]);
        return pen;
    }

    private async Task<MealPlan?> ActivePlanAsync(int userId, bool tracked, DateOnly start)
    {
        IQueryable<MealPlan> query = _db.MealPlans.Include(p => p.Details).ThenInclude(d => d.Swaps);
        if (!tracked) query = query.AsNoTracking();
        return await query
            .Where(p => p.UserId == userId && p.Status == ActiveStatus && p.StartDate == start)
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

    /// <summary>The week the detail rows describe, or null when a meal still to come no longer fits the board.</summary>
    private static Restored? Restore(MealPlan plan, Loaded loaded)
    {
        var engine = loaded.Engine;
        var read = ReadWeek(plan, loaded);
        for (var day = 0; day < 7; day++)
        {
            if (IsPast(plan.StartDate, day)) continue;
            for (var slot = 0; slot < read.Week[day].Count; slot++)
            {
                var row = read.Week[day][slot];
                var details = SlotDetails(plan, day, slot);
                if (row.Confirmed || details.Count == 0) continue;
                if (row.Packed || !row.Meal.Parts.All(p => engine.IsLive(p.FoodId)) || !engine.Ok(row.Meal)) return null;
                // a price change on the board makes the stored week stale
                if (details.Sum(d => d.Cost) != (decimal)row.Meal.Parts.Sum(p => p.Price)) return null;
            }
        }
        return read;
    }

    /// <summary>
    /// Every slot as stored, without checking it against the board. Past and confirmed meals keep the price they were
    /// planned at. A dish that is gone altogether reads as packed from home.
    /// </summary>
    private static Restored ReadWeek(MealPlan plan, Loaded loaded)
    {
        var engine = loaded.Engine;
        var week = new List<PlannerRow>[7];
        var fromHome = PlannerEngine.AllPacked();
        for (var day = 0; day < 7; day++)
        {
            var past = IsPast(plan.StartDate, day);
            var rows = new List<PlannerRow>();
            for (var slot = 0; slot < 5; slot++)
            {
                var details = SlotDetails(plan, day, slot);
                var main = MainDetail(details, engine);
                if (main == null && slot == 4) break;
                var confirmed = loaded.Confirmed.Contains((day, slot));
                var rice = details.FirstOrDefault(d => d != main);
                var meal = main == null ? null : engine.Compose(main.FoodId, rice == null ? 0 : (int)rice.Servings, true);
                if (meal != null && (past || confirmed)) meal.Price = (double)details.Sum(d => d.Cost);
                if (meal != null && slot == 0) fromHome[day] = false;
                meal ??= slot == 0 ? engine.PackedBreakfast : engine.PackedMeal;
                rows.Add(new PlannerRow
                {
                    Slot = PlannerEngine.Meals[slot],
                    Meal = meal,
                    Packed = meal.Packed,
                    Swapped = main != null && main.Swaps.Count > 0,
                    Kept = main != null && main.Kept,
                    Confirmed = confirmed,
                });
            }
            week[day] = rows;
        }
        return new Restored(week, fromHome);
    }

    private static bool CanSwap(Restored r, int day, int slot)
    {
        return day >= 0 && day < 7 && slot > 0 && slot < r.Week[day].Count && !r.Week[day][slot].Packed;
    }

    private static void AddDetails(MealPlan plan, int day, int slot, PlannerRow row)
    {
        var meal = row.Meal;
        if (meal.Packed) return;
        // a past meal keeps its planned price, the difference to today's board goes on the dish
        var off = (decimal)(meal.Price - meal.Parts.Sum(p => p.Price));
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
                Cost = Math.Max(0, (decimal)part.Price + (isRice ? 0 : off)),
                Kept = !isRice && row.Kept,
            });
        }
    }

    /// <summary>Put a meal in a slot, reusing the slot's rows. Answers with the row of the dish that names the meal.</summary>
    private MealPlanDetail WriteMeal(MealPlan plan, int day, int slot, PlannerMeal meal, PlannerEngine engine)
    {
        var details = SlotDetails(plan, day, slot);
        var main = MainDetail(details, engine);
        var rice = details.FirstOrDefault(d => d != main);
        MealPlanDetail New()
        {
            var d = new MealPlanDetail { DayNo = day + 1, MealTypeId = MealTypeFor(slot) };
            plan.Details.Add(d);
            return d;
        }
        if (meal.Cups > 0)
        {
            rice ??= New();
            rice.FoodId = meal.Parts[0].FoodId;
            rice.Servings = meal.Cups;
            rice.Cost = (decimal)meal.Parts[0].Price;
        }
        else if (rice != null)
        {
            plan.Details.Remove(rice);
            _db.MealPlanDetails.Remove(rice);
        }
        main ??= New();
        main.FoodId = meal.Main!.FoodId;
        main.Servings = 1m;
        main.Cost = (decimal)meal.Main.Price;
        return main;
    }

    private void RemoveSlot(MealPlan plan, int day, int slot, PlannerEngine engine)
    {
        foreach (var d in SlotDetails(plan, day, slot))
        {
            plan.Details.Remove(d);
            _db.MealPlanDetails.Remove(d);
        }
    }

    /// <summary>The swaps of a meal that carries over belong to its new row.</summary>
    private static void MoveSwaps(MealPlan from, MealPlan to, int day, int fromSlot, int toSlot, PlannerEngine engine)
    {
        var old = MainDetail(SlotDetails(from, day, fromSlot), engine);
        var now = MainDetail(SlotDetails(to, day, toSlot), engine);
        if (old == null || now == null) return;
        foreach (var swap in old.Swaps.ToList())
        {
            old.Swaps.Remove(swap);
            now.Swaps.Add(swap);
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
            Next = plan.StartDate > Today(),
            Hidden = loaded.Hidden,
            DayBudgets = Enumerable.Range(0, 7).Select(loaded.Engine.OwnBudgetOn).ToArray(),
            Days = restored.Week.Select((rows, day) => rows.Select(x => new RowDto
            {
                Slot = x.Slot,
                Packed = x.Packed,
                Swapped = x.Swapped,
                Kept = x.Kept,
                Confirmed = x.Confirmed,
                Open = !x.Confirmed && !IsPast(plan.StartDate, day),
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
            SoldAt = m.Main?.SoldAt,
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

    /// <summary>The Monday the request is about: this week's, or next week's with Next.</summary>
    private static DateOnly StartOf(PlannerRequest req) => Monday(Today()).AddDays(req.Next ? 7 : 0);

    private static bool IsPast(DateOnly start, int day) => start.AddDays(day) < Today();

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
