using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// The food log in the database: servings are IntakeLog rows (one row per serving, or one per part of a confirmed
/// planned meal, which has PlanSlot set), a student's own foods are FoodItem rows with OwnerUserId set. Every method works only on the signed-in student's rows.
/// </summary>
public class IntakeService
{
    private const string KcalCode = "KCAL";
    private const string SnackCategory = "Snack";
    private const string OwnSource = "Estimate";
    private const string OwnMethod = "Estimate";

    private readonly AppDbContext _db;
    private readonly FoodBoardService _board;
    private readonly NutritionService _nutrition;

    private readonly StatsService _stats;

    public IntakeService(AppDbContext db, FoodBoardService board, NutritionService nutrition, StatsService stats)
    {
        _stats = stats;
        _db = db;
        _board = board;
        _nutrition = nutrition;
    }

    // ---------- reads ----------

    /// <summary>The current week: quick picks, own foods and every logged serving. With a day, only that day's servings.</summary>
    public async Task<IntakeWeekDto> GetWeekAsync(int userId, DateOnly? day = null)
    {
        var today = IntakeRules.Today();
        var monday = IntakeRules.Monday(today);
        var from = day ?? monday;
        var to = day ?? monday.AddDays(6);

        var logs = await _db.IntakeLogs.AsNoTracking()
            .Where(l => l.UserId == userId && l.LogDate >= from && l.LogDate <= to)
            .OrderBy(l => l.LogId)
            .ToListAsync();

        var pickIds = IntakeRules.QuickPicks.Select(p => p.SeedFoodId).ToList();
        var logIds = logs.Select(l => l.FoodId).Distinct().ToList();
        var foods = await _db.FoodItems.AsNoTracking()
            .Include(f => f.Nutrients).ThenInclude(n => n.Nutrient)
            .Include(f => f.Allergens).ThenInclude(a => a.Allergy)
            .AsSplitQuery()
            .Where(f => (f.OwnerUserId == null && (pickIds.Contains(f.FoodId) || logIds.Contains(f.FoodId)))
                || f.OwnerUserId == userId)
            .ToListAsync();
        var byId = foods.ToDictionary(f => f.FoodId);

        var week = new IntakeWeekDto
        {
            Today = IntakeRules.Iso(today),
            WeekStart = IntakeRules.Iso(monday),
            Stats = await _stats.GetAsync(userId),
        };

        foreach (var pick in IntakeRules.QuickPicks)
        {
            // a dish switched off on the board leaves the list
            if (!byId.TryGetValue(pick.SeedFoodId, out var f) || !f.IsActive) continue;
            var dto = ToFood(f);
            dto.Id = pick.Key;
            dto.Pick = pick.Key;
            week.Picks.Add(dto);
        }
        week.Picks.Add(new IntakeFoodDto
        {
            Id = IntakeRules.PandesalKey,
            Pick = IntakeRules.PandesalKey,
            N = IntakeRules.PandesalName,
            Serving = IntakeRules.DefaultServing,
            P = 0,
            K = IntakeRules.PandesalKcal,
            Al = new List<string> { IntakeRules.PandesalAllergen },
            Dot = "B",
            C = "#5F6F65",
        });

        week.Foods = foods
            .Where(f => f.OwnerUserId == userId && f.IsActive && f.Notes == IntakeRules.OwnFoodNote)
            .OrderBy(f => f.FoodId)
            .Select(ToFood)
            .ToList();

        // confirmed planned meals are listed with the plan (Stats), these are the added servings
        foreach (var log in logs.Where(l => l.PlanSlot == null))
        {
            if (!byId.TryGetValue(log.FoodId, out var f)) continue;
            var food = ToFood(f);
            week.Entries.Add(new IntakeEntryDto
            {
                LogId = log.LogId,
                Date = IntakeRules.Iso(log.LogDate),
                Slot = log.MealTypeId - 1,
                FoodId = log.FoodId,
                N = food.N,
                Serving = food.Serving,
                P = (double)log.ActualCost,
                K = food.K * (double)log.Servings,
                Dot = food.Dot,
                C = food.C,
                Ink = food.Ink,
                Custom = food.Custom,
            });
        }
        return week;
    }

    // ---------- writes ----------

    /// <summary>Add one serving of a board dish, a quick pick or an own food to a meal of a day.</summary>
    public async Task<ApiResult> AddAsync(int userId, AddIntakeRequest req)
    {
        if (!TryDay(req.Date, out var day)) return ApiResult.Fail(IntakeRules.DayMessage, "date");
        if (day > IntakeRules.Today()) return ApiResult.Fail(IntakeRules.FutureAddMessage, "date");
        if (!IntakeRules.ValidSlot(req.Slot)) return ApiResult.Fail(IntakeRules.SlotMessage, "slot");

        FoodItem? food;
        if (req.Pick == IntakeRules.PandesalKey)
        {
            food = await PandesalAsync(userId);
            if (food == null) return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        else
        {
            var pick = IntakeRules.QuickPicks.FirstOrDefault(p => p.Key == req.Pick);
            var id = pick?.SeedFoodId ?? req.FoodId;
            food = await _db.FoodItems
                .Include(f => f.Allergens).ThenInclude(a => a.Allergy)
                .FirstOrDefaultAsync(f => f.FoodId == id && f.IsActive && (f.OwnerUserId == null || f.OwnerUserId == userId));
            if (food == null) return ApiResult.Fail(IntakeRules.GoneDishMessage);
        }

        var names = food.FoodId == 0
            ? new List<string> { IntakeRules.PandesalAllergen }
            : food.Allergens.Select(a => a.Allergy.Name).ToList();
        if (food.Notes == IntakeRules.PandesalNote && names.Count == 0) names.Add(IntakeRules.PandesalAllergen);
        var conflicts = await ConflictsAsync(userId, names);
        if (conflicts.Count > 0) return ApiResult.Fail(_nutrition.AllergenReason(conflicts), "allergens");

        _db.IntakeLogs.Add(new IntakeLog
        {
            UserId = userId,
            LogDate = day,
            MealTypeId = IntakeRules.MealTypeFor(req.Slot),
            Food = food,
            Servings = 1m,
            ActualCost = food.Price,
        });
        return await SaveAsync(userId);
    }

    /// <summary>Save a food the student typed in and log one serving of it.</summary>
    public async Task<ApiResult> AddOwnFoodAsync(int userId, OwnFoodRequest req)
    {
        if (!TryDay(req.Date, out var day)) return ApiResult.Fail(IntakeRules.DayMessage, "date");
        if (day > IntakeRules.Today()) return ApiResult.Fail(IntakeRules.FutureAddMessage, "date");
        if (!IntakeRules.ValidSlot(req.Slot)) return ApiResult.Fail(IntakeRules.SlotMessage, "slot");

        var name = IntakeRules.CleanText(req.Name, IntakeRules.NameLength);
        var error = IntakeRules.OwnFoodError(name, req.Kcal, req.Price);
        if (error != null) return ApiResult.Fail(error.Value.Message, error.Value.Field);
        var serving = IntakeRules.CleanText(req.Serving, IntakeRules.ServingLength);
        if (serving.Length == 0) serving = IntakeRules.DefaultServing;

        var allergies = await _db.Allergies.ToListAsync();
        var picked = _nutrition.NormalizeAllergens(req.Allergens, allergies.Select(a => a.Name).ToList());
        var conflicts = await ConflictsAsync(userId, picked);
        if (conflicts.Count > 0)
        {
            return ApiResult.Fail(_nutrition.AllergenReason(conflicts) + IntakeRules.NotSavedSuffix, "allergens");
        }

        var food = await NewPrivateFoodAsync(userId, name, serving, IntakeRules.ClampKcal(req.Kcal!.Value),
            IntakeRules.ClampPrice(req.Price!.Value), IntakeRules.OwnFoodNote);
        if (food == null) return ApiResult.Fail(FoodBoardService.GenericMessage);
        foreach (var a in allergies.Where(a => picked.Contains(a.Name)))
        {
            food.Allergens.Add(new FoodAllergen { AllergyId = a.AllergyId });
        }

        _db.IntakeLogs.Add(new IntakeLog
        {
            UserId = userId,
            LogDate = day,
            MealTypeId = IntakeRules.MealTypeFor(req.Slot),
            Food = food,
            Servings = 1m,
            ActualCost = food.Price,
        });
        return await SaveAsync(userId);
    }

    /// <summary>Remove one logged serving.</summary>
    public async Task<ApiResult> RemoveAsync(int userId, int logId)
    {
        var log = await _db.IntakeLogs.FirstOrDefaultAsync(l => l.LogId == logId && l.UserId == userId && l.PlanSlot == null);
        if (log == null) return ApiResult.Fail(IntakeRules.GoneEntryMessage);
        _db.IntakeLogs.Remove(log);
        return await SaveAsync(userId);
    }

    /// <summary>
    /// Take a food out of the student's list and clear its servings in the current week (what the confirm box says).
    /// The row stays switched off so servings of earlier weeks keep their name and calories.
    /// </summary>
    public async Task<ApiResult> RemoveOwnFoodAsync(int userId, int foodId)
    {
        var food = await _db.FoodItems.FirstOrDefaultAsync(f =>
            f.FoodId == foodId && f.OwnerUserId == userId && f.IsActive && f.Notes == IntakeRules.OwnFoodNote);
        if (food == null) return ApiResult.Fail(IntakeRules.GoneFoodMessage);
        food.IsActive = false;

        var monday = IntakeRules.Monday(IntakeRules.Today());
        var sunday = monday.AddDays(6);
        var logs = await _db.IntakeLogs
            .Where(l => l.UserId == userId && l.FoodId == foodId && l.LogDate >= monday && l.LogDate <= sunday)
            .ToListAsync();
        _db.IntakeLogs.RemoveRange(logs);
        return await SaveAsync(userId);
    }

    // ---------- confirming planned meals ----------

    /// <summary>
    /// Record planned meals of a day as eaten: one meal (slot) or all of them. A meal already recorded is left alone,
    /// so tapping twice changes nothing.
    /// </summary>
    public async Task<ApiResult> ConfirmAsync(int userId, ConfirmRequest req)
    {
        if (!TryDay(req.Date, out var day)) return ApiResult.Fail(IntakeRules.DayMessage, "date");
        if (day > IntakeRules.Today()) return ApiResult.Fail(IntakeRules.FutureConfirmMessage, "date");
        if (req.Slot is < 0 or > 4) return ApiResult.Fail(IntakeRules.SlotMessage, "slot");

        // one confirmation at a time per student, so two taps or two tabs cannot both insert
        await using var tx = await _db.Database.BeginTransactionAsync();
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({userId})");

        var data = await _stats.LoadAsync(userId);
        if (data.FirstPlan == null || !data.Plans.ContainsKey(IntakeRules.Monday(day)))
        {
            return ApiResult.Fail(IntakeRules.NoPlanMessage);
        }
        if (day < data.FirstPlan) return ApiResult.Fail(IntakeRules.BeforePlanMessage, "date");

        var meals = StatsService.Meals(data, day)
            .Where(m => !m.Confirmed && (req.Slot == null || m.Slot == req.Slot))
            .ToList();
        FoodItem? homeMeal = null;
        foreach (var meal in meals)
        {
            var type = StatsRules.MealTypeFor(meal.Slot);
            if (meal.FromHome)
            {
                var food = meal.Slot == 0
                    ? await HomeBreakfastAsync(userId, data.HomeBreakfast)
                    : homeMeal ??= await HomeFoodAsync(userId, IntakeRules.HomeMealName, IntakeRules.HomeMealNote,
                        new Dictionary<string, decimal> { [KcalCode] = 0 });
                if (food == null) return ApiResult.Fail(FoodBoardService.GenericMessage);
                _db.IntakeLogs.Add(new IntakeLog
                {
                    UserId = userId, LogDate = day, MealTypeId = type, Food = food, Servings = 1m, ActualCost = 0,
                    PlanSlot = meal.Slot,
                });
                continue;
            }
            foreach (var part in meal.Parts)
            {
                _db.IntakeLogs.Add(new IntakeLog
                {
                    UserId = userId, LogDate = day, MealTypeId = type, FoodId = part.FoodId,
                    Servings = (decimal)part.Servings, ActualCost = (decimal)part.Cost, PlanSlot = meal.Slot,
                });
            }
        }
        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException)
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(string.Empty, await GetWeekAsync(userId));
    }

    /// <summary>Take back one confirmed meal (slot) of a day, or all of them.</summary>
    public async Task<ApiResult> UnconfirmAsync(int userId, ConfirmRequest req)
    {
        if (!TryDay(req.Date, out var day)) return ApiResult.Fail(IntakeRules.DayMessage, "date");
        var rows = await _db.IntakeLogs
            .Where(l => l.UserId == userId && l.LogDate == day && l.PlanSlot != null
                && (req.Slot == null || l.PlanSlot == req.Slot))
            .ToListAsync();
        _db.IntakeLogs.RemoveRange(rows);
        return await SaveAsync(userId);
    }

    /// <summary>
    /// The hidden food for a breakfast from home, with the engine's estimate as its nutrients. A new row is made when
    /// the estimate changes (new profile), so earlier days keep the numbers they were confirmed with.
    /// </summary>
    private async Task<FoodItem?> HomeBreakfastAsync(int userId, PlannerNutrients? n)
    {
        var amounts = new Dictionary<string, decimal> { [KcalCode] = (decimal)(n?.Kcal ?? 0) };
        if (n is { } v)
        {
            amounts["PROT"] = (decimal)v.Protein;
            amounts["CARB"] = (decimal)v.Carbs;
            amounts["FAT"] = (decimal)v.Fat;
            amounts["NA"] = (decimal)v.Sodium;
            amounts["FE"] = (decimal)v.Iron;
            amounts["VITA"] = (decimal)v.VitA;
            amounts["VITC"] = (decimal)v.VitC;
        }
        return await HomeFoodAsync(userId, IntakeRules.HomeBreakfastName, IntakeRules.HomeBreakfastNote, amounts);
    }

    private async Task<FoodItem?> HomeFoodAsync(int userId, string name, string note, Dictionary<string, decimal> amounts)
    {
        var found = await _db.FoodItems
            .Include(f => f.Nutrients).ThenInclude(x => x.Nutrient)
            .Where(f => f.OwnerUserId == userId && f.Notes == note)
            .ToListAsync();
        var same = found.FirstOrDefault(f => f.Nutrients.Count == amounts.Count
            && f.Nutrients.All(x => amounts.TryGetValue(x.Nutrient.Code, out var v) && v == x.AmountPerServing));
        if (same != null) return same;

        var food = await NewPrivateFoodAsync(userId, name, IntakeRules.DefaultServing,
            (int)amounts[KcalCode], 0, note);
        if (food == null) return null;
        var lookup = await _db.Nutrients.ToDictionaryAsync(x => x.Code, x => x.NutrientId);
        foreach (var (code, amount) in amounts)
        {
            if (code == KcalCode || !lookup.TryGetValue(code, out var id)) continue;
            food.Nutrients.Add(new FoodNutrient { NutrientId = id, AmountPerServing = amount });
        }
        return food;
    }

    // ---------- plumbing ----------

    private static bool TryDay(string? text, out DateOnly day)
    {
        var today = IntakeRules.Today();
        if (string.IsNullOrEmpty(text))
        {
            day = today;
            return true;
        }
        return IntakeRules.TryIso(text, out day) && IntakeRules.InCurrentWeek(day, today);
    }

    private async Task<List<string>> ConflictsAsync(int userId, IReadOnlyList<string> foodAllergens)
    {
        var mine = await _db.UserAllergies.AsNoTracking()
            .Where(a => a.Profile.UserId == userId)
            .Select(a => a.Allergy.Name)
            .ToListAsync();
        var known = await _db.Allergies.AsNoTracking().Select(a => a.Name).ToListAsync();
        return _nutrition.AllergenConflicts(mine, foodAllergens, known);
    }

    /// <summary>The student's hidden pandesal row, made on first use.</summary>
    private async Task<FoodItem?> PandesalAsync(int userId)
    {
        var found = await _db.FoodItems
            .Include(f => f.Allergens).ThenInclude(a => a.Allergy)
            .FirstOrDefaultAsync(f => f.OwnerUserId == userId && f.Notes == IntakeRules.PandesalNote);
        if (found != null) return found;

        var food = await NewPrivateFoodAsync(userId, IntakeRules.PandesalName, IntakeRules.DefaultServing,
            IntakeRules.PandesalKcal, 0, IntakeRules.PandesalNote);
        if (food == null) return null;
        var wheat = await _db.Allergies.FirstOrDefaultAsync(a => a.Name == IntakeRules.PandesalAllergen);
        if (wheat != null)
        {
            food.Allergens.Add(new FoodAllergen { AllergyId = wheat.AllergyId, Allergy = wheat });
        }
        return food;
    }

    /// <summary>A private FoodItem with its calories, not yet saved. Null when a lookup row is missing.</summary>
    private async Task<FoodItem?> NewPrivateFoodAsync(int userId, string name, string serving, int kcal, int price, string note)
    {
        var category = await _db.FoodCategories.FirstOrDefaultAsync(c => c.Name == SnackCategory);
        var source = await _db.FoodSources.FirstOrDefaultAsync(s => s.Name == OwnSource);
        var energy = await _db.Nutrients.FirstOrDefaultAsync(n => n.Code == KcalCode);
        if (category == null || source == null || energy == null) return null;

        var food = new FoodItem
        {
            Name = name,
            CategoryId = category.CategoryId,
            ServingQty = 1m,
            ServingUnit = "serving",
            ServingGrams = 0m,
            DataMethod = OwnMethod,
            Price = price,
            SourceId = source.SourceId,
            IsActive = true,
            ServingDescription = serving,
            Notes = note,
            OwnerUserId = userId,
        };
        food.Nutrients.Add(new FoodNutrient { NutrientId = energy.NutrientId, AmountPerServing = kcal });
        // The seeded rows carry explicit ids, so make sure the id sequence is past them before the insert.
        await _board.SyncSequenceAsync("FoodItem", "FoodId");
        _db.FoodItems.Add(food);
        return food;
    }

    private async Task<ApiResult> SaveAsync(int userId)
    {
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return ApiResult.Fail(FoodBoardService.GenericMessage);
        }
        return ApiResult.Success(string.Empty, await GetWeekAsync(userId));
    }

    private static IntakeFoodDto ToFood(FoodItem f)
    {
        var own = f.OwnerUserId != null;
        var pick = own ? null : IntakeRules.QuickPicks.FirstOrDefault(p => p.SeedFoodId == f.FoodId);
        var pandesal = f.Notes == IntakeRules.PandesalNote && own;
        var initial = f.Name.Trim().Length > 0 ? f.Name.Trim().Substring(0, 1).ToUpperInvariant() : "?";
        var kcal = f.Nutrients.FirstOrDefault(n => n.Nutrient.Code == KcalCode);
        var dto = new IntakeFoodDto
        {
            Id = own ? "cf-" + f.FoodId.ToString(CultureInfo.InvariantCulture) : "f-" + f.FoodId.ToString(CultureInfo.InvariantCulture),
            FoodId = f.FoodId,
            N = f.Name,
            Serving = own ? f.ServingDescription ?? IntakeRules.DefaultServing : IntakeRules.DefaultServing,
            P = (double)f.Price,
            K = kcal == null ? 0 : (double)kcal.AmountPerServing,
            Al = f.Allergens.OrderBy(a => a.AllergyId).Select(a => a.Allergy.Name).ToList(),
            Dot = initial,
            C = own ? "var(--stamp)" : "var(--muted)",
            Ink = own ? "var(--primary-ink)" : null,
            Custom = own && !pandesal,
        };
        if (pandesal)
        {
            dto.Dot = "B";
            dto.C = "#5F6F65";
            dto.Ink = null;
        }
        if (pick != null)
        {
            // the short name only while the dish still carries its catalogue name
            var seed = Data.Seed.FoodSeed.FoodItems.FirstOrDefault(s => s.FoodId == f.FoodId);
            if (seed != null && seed.Name == f.Name) dto.N = pick.ShortName;
            dto.Dot = pick.Dot;
            dto.C = pick.Color;
            dto.Ink = pick.Ink;
        }
        return dto;
    }
}
