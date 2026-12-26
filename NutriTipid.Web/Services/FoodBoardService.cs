using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Data.Seed;
using NutriTipid.Web.Models;

namespace NutriTipid.Web.Services;

/// <summary>
/// The food and price board in the database: dish list, price edits with their history, add and edit dish, the on/off
/// switch and the allergen lookup. The admin pages call it through AdminController; the session bridge and GET /api/foods
/// call GetClientBoardAsync to hand every signed-in page the board in the shapes board.js already reads.
/// </summary>
public class FoodBoardService
{
    public const string GenericMessage = "Something went wrong. Try again.";
    private const string KcalCode = "KCAL";
    private const string ProteinCode = "PROT";

    /// <summary>camelCase, strings escaped for HTML (the bridge writes this JSON into a script tag).</summary>
    public static readonly JsonSerializerOptions ClientJson = new(JsonSerializerDefaults.Web);

    // The 67 seeded dishes keep their catalogue name as a stable key even after an admin renames them,
    // exactly like the prototype kept price and on/off flags attached to the original name.
    private static readonly Dictionary<int, string> SeedNames = FoodSeed.FoodItems.ToDictionary(f => f.FoodId, f => f.Name);

    private readonly AppDbContext _db;

    public FoodBoardService(AppDbContext db)
    {
        _db = db;
    }

    // ---------- reads ----------

    private IQueryable<FoodItem> FoodsWithDetails()
    {
        // Board dishes only: a student's own foods are private and never reach the board, the planner or the admin pages.
        return _db.FoodItems
            .Where(f => f.OwnerUserId == null)
            .Include(f => f.Category)
            .Include(f => f.Source)
            .Include(f => f.Nutrients).ThenInclude(n => n.Nutrient)
            .Include(f => f.Allergens).ThenInclude(a => a.Allergy)
            .AsSplitQuery();
    }

    private static string KeyOf(FoodItem f)
    {
        return SeedNames.TryGetValue(f.FoodId, out var seeded) ? seeded : f.Name;
    }

    private static double? AmountOf(FoodItem f, string code)
    {
        var hit = f.Nutrients.FirstOrDefault(n => n.Nutrient.Code == code);
        return hit == null ? null : (double)hit.AmountPerServing;
    }

    private static List<string> AllergenNames(FoodItem f)
    {
        return f.Allergens.OrderBy(a => a.AllergyId).Select(a => a.Allergy.Name).ToList();
    }

    private static BoardDish ToRow(FoodItem f)
    {
        var rawCat = BoardRules.CatKey(f.Category.Name);
        return new BoardDish
        {
            Id = f.FoodId,
            Key = KeyOf(f),
            Name = f.Name,
            Cat = BoardRules.CatLabel(rawCat),
            RawCat = rawCat,
            Price = f.Price,
            Kcal = AmountOf(f, KcalCode) ?? 0,
            Protein = AmountOf(f, ProteinCode) ?? 0,
            Carbs = AmountOf(f, "CARB"),
            Fat = AmountOf(f, "FAT"),
            Sodium = AmountOf(f, "NA"),
            Iron = AmountOf(f, "FE"),
            VitA = AmountOf(f, "VITA"),
            VitC = AmountOf(f, "VITC"),
            Serving = f.ServingDescription,
            Grams = f.ServingGrams > 0 ? (double)f.ServingGrams : null,
            Al = AllergenNames(f),
            Nsrc = BoardRules.TableSource(f.Source.Name),
            Source = f.Source.Name,
            Method = f.DataMethod,
            Active = f.IsActive,
            SoldAt = f.SoldAt,
            Base = SeedNames.ContainsKey(f.FoodId),
        };
    }

    /// <summary>Every dish with its category, nutrients and allergens, switched-off ones too (the planner reads these).</summary>
    public async Task<List<FoodItem>> GetFoodsAsync()
    {
        return await FoodsWithDetails().AsNoTracking().OrderBy(f => f.FoodId).ToListAsync();
    }

    /// <summary>Every dish (switched-off ones too) and the allergen lookup, for the admin board.</summary>
    public async Task<BoardSnapshot> GetBoardAsync()
    {
        var foods = await FoodsWithDetails().AsNoTracking().OrderBy(f => f.FoodId).ToListAsync();
        var allergies = await _db.Allergies.AsNoTracking().OrderBy(a => a.AllergyId).ToListAsync();
        var usedByDish = await _db.FoodAllergens.AsNoTracking().Select(x => x.AllergyId).Distinct().ToListAsync();
        var usedByUser = await _db.UserAllergies.AsNoTracking().Select(x => x.AllergyId).Distinct().ToListAsync();

        var snap = new BoardSnapshot();
        foreach (var f in foods)
        {
            snap.Dishes.Add(ToRow(f));
        }
        foreach (var a in allergies)
        {
            snap.Allergens.Add(new BoardAllergen
            {
                Name = a.Name,
                Used = usedByDish.Contains(a.AllergyId) || usedByUser.Contains(a.AllergyId),
            });
        }
        snap.Reports = await ReportsAsync(foods);
        return snap;
    }

    /// <summary>"Not available" reports of the last seven days that no admin cleared, most students first.</summary>
    private async Task<List<BoardReport>> ReportsAsync(List<FoodItem> foods)
    {
        var today = IntakeRules.Today();
        var since = today.AddDays(-6);
        var rows = await _db.DishReports.AsNoTracking()
            .Where(x => x.ClearedAt == null && x.ReportDate >= since && x.Food.IsActive)
            .Select(x => new { x.FoodId, x.UserId, x.ReportDate })
            .ToListAsync();
        return rows.GroupBy(x => x.FoodId)
            .Select(g => new BoardReport
            {
                FoodId = g.Key,
                Name = foods.FirstOrDefault(f => f.FoodId == g.Key)?.Name ?? string.Empty,
                Students = g.Select(x => x.UserId).Distinct().Count(),
                LastDate = ProgressService.FmtDate(g.Max(x => x.ReportDate)),
                Today = g.Max(x => x.ReportDate) == today,
            })
            .OrderByDescending(x => x.Today).ThenByDescending(x => x.Students).ThenBy(x => x.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The admin has seen to it: the dish's open reports leave the list.</summary>
    public async Task<ApiResult> ClearReportsAsync(int foodId)
    {
        await ClearOpenReportsAsync(foodId);
        return await TrySaveAsync()
            ? ApiResult.Success("Report cleared.", await GetBoardAsync())
            : ApiResult.Fail(GenericMessage);
    }

    private async Task ClearOpenReportsAsync(int foodId)
    {
        foreach (var report in await _db.DishReports.Where(x => x.FoodId == foodId && x.ClearedAt == null).ToListAsync())
        {
            report.ClearedAt = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// The board for the pages that still read localStorage, in the exact shapes board.js reads:
    /// priceboard {v, prices, inactive}, dishes {extras}, dishmeta {v, edits} and allergens {v, list}.
    /// </summary>
    public async Task<ClientBoard> GetClientBoardAsync()
    {
        var foods = await FoodsWithDetails().AsNoTracking().OrderBy(f => f.FoodId).ToListAsync();
        var allergies = await _db.Allergies.AsNoTracking().OrderBy(a => a.AllergyId).ToListAsync();

        var board = new ClientBoard();
        foreach (var f in foods)
        {
            var key = KeyOf(f);
            var rawCat = BoardRules.CatKey(f.Category.Name);
            var al = AllergenNames(f);
            var table = BoardRules.TableSource(f.Source.Name);

            board.Priceboard.Prices[key] = f.Price;
            if (!f.IsActive)
            {
                board.Priceboard.Inactive.Add(key);
            }

            if (SeedNames.ContainsKey(f.FoodId))
            {
                board.Dishmeta.Edits[key] = new ClientMeta
                {
                    Name = f.Name == key ? null : f.Name,
                    Cat = rawCat,
                    Al = al,
                    Kcal = AmountOf(f, KcalCode) ?? 0,
                    Protein = AmountOf(f, ProteinCode) ?? 0,
                    Carbs = AmountOf(f, "CARB"),
                    Fat = AmountOf(f, "FAT"),
                    Sodium = AmountOf(f, "NA"),
                    Iron = AmountOf(f, "FE"),
                    VitA = AmountOf(f, "VITA"),
                    VitC = AmountOf(f, "VITC"),
                    Serving = f.ServingDescription,
                    Grams = f.ServingGrams > 0 ? (double)f.ServingGrams : null,
                    Source = table,
                };
            }
            else
            {
                board.Dishes.Extras.Add(new ClientExtraDish
                {
                    Name = f.Name,
                    Price = f.Price,
                    Kcal = AmountOf(f, KcalCode) ?? 0,
                    Protein = AmountOf(f, ProteinCode) ?? 0,
                    Cat = rawCat,
                    Al = al,
                    Source = table ?? "Computed",
                    Carbs = AmountOf(f, "CARB"),
                    Fat = AmountOf(f, "FAT"),
                    Sodium = AmountOf(f, "NA"),
                    Iron = AmountOf(f, "FE"),
                    VitA = AmountOf(f, "VITA"),
                    VitC = AmountOf(f, "VITC"),
                });
            }
        }
        board.Allergens.List = allergies.Select(a => a.Name).ToList();
        return board;
    }

    // ---------- price ----------

    /// <summary>Set a dish's price (positive multiple of 5) and write the PriceHistory row with the admin's id.</summary>
    public async Task<ApiResult> SetPriceAsync(int foodId, double? price, int adminId)
    {
        var error = BoardRules.PriceError(price, false);
        if (error != null)
        {
            return ApiResult.Fail(error, "price");
        }
        var food = await _db.FoodItems.FirstOrDefaultAsync(f => f.FoodId == foodId && f.OwnerUserId == null);
        if (food == null)
        {
            return ApiResult.Fail("That dish is no longer on the board.");
        }

        var newPrice = (decimal)price!.Value;
        if (newPrice != food.Price)
        {
            ApplyPrice(food, newPrice, adminId);
            if (!await TrySaveAsync())
            {
                return ApiResult.Fail(GenericMessage);
            }
        }
        return ApiResult.Success("Price saved.", await GetBoardAsync());
    }

    private void ApplyPrice(FoodItem food, decimal newPrice, int adminId)
    {
        _db.PriceHistories.Add(new PriceHistory
        {
            FoodId = food.FoodId,
            OldPrice = food.Price,
            NewPrice = newPrice,
            UpdatedBy = adminId,
            UpdatedAt = DateTime.UtcNow,
        });
        food.Price = newPrice;
    }

    // ---------- add and edit dish ----------

    /// <summary>Add a dish: name, category, price, kcal, protein, allergens and nutrient source. Other nutrients stay absent.</summary>
    public async Task<ApiResult> AddDishAsync(DishRequest? req)
    {
        if (req == null)
        {
            return ApiResult.Fail(GenericMessage);
        }

        var name = BoardRules.CleanName(req.Name);
        var taken = await TakenNamesAsync(null);
        var nameError = BoardRules.NameError(name, taken);
        if (nameError != null)
        {
            return ApiResult.Fail(nameError, "name");
        }
        var categoryName = BoardRules.CategoryNameForLabel(req.Cat);
        if (categoryName == null)
        {
            return ApiResult.Fail("Pick a category from the list.", "cat");
        }
        var priceError = BoardRules.PriceError(req.Price, true);
        if (priceError != null)
        {
            return ApiResult.Fail(priceError, "price");
        }
        var wholeError = BoardRules.WholeError(req.Kcal, req.Protein);
        if (wholeError != null)
        {
            return ApiResult.Fail(wholeError, "kcal");
        }
        var choice = BoardRules.SourceFor(req.Source);
        if (choice == null)
        {
            return ApiResult.Fail("Pick a nutrient source from the list.", "source");
        }

        var otherError = BoardRules.OtherNutrientError(Others(req).Select(x => x.Amount));
        if (otherError != null)
        {
            return ApiResult.Fail(otherError, "nutrients");
        }
        var servingError = BoardRules.ServingError(req.Serving, req.Grams);
        if (servingError != null)
        {
            return ApiResult.Fail(servingError, "serving");
        }
        if (!BoardRules.SellerOk(req.SoldAt))
        {
            return ApiResult.Fail("Pick where the dish is sold from the list.", "soldAt");
        }

        var allergies = await _db.Allergies.ToListAsync();
        var picked = PickAllergies(allergies, req.Allergens);
        if (picked == null)
        {
            return ApiResult.Fail("Pick allergens from the list.", "allergens");
        }

        var category = await _db.FoodCategories.FirstOrDefaultAsync(c => c.Name == categoryName);
        var source = await FindSourceAsync(choice.Value.Source);
        var nutrients = await _db.Nutrients.Where(n => n.Code == KcalCode || n.Code == ProteinCode).ToListAsync();
        var kcalNutrient = nutrients.FirstOrDefault(n => n.Code == KcalCode);
        var proteinNutrient = nutrients.FirstOrDefault(n => n.Code == ProteinCode);
        if (category == null || source == null || kcalNutrient == null || proteinNutrient == null)
        {
            return ApiResult.Fail(GenericMessage);
        }

        var food = new FoodItem
        {
            Name = name,
            CategoryId = category.CategoryId,
            ServingQty = 1m,
            ServingUnit = "serving",
            ServingGrams = (decimal)(req.Grams ?? 0),
            ServingDescription = BoardRules.Serving(req.Serving),
            DataMethod = choice.Value.Method,
            Price = (decimal)req.Price!.Value,
            SourceId = source.SourceId,
            IsActive = true,
            Notes = "Added on the admin board.",
            SoldAt = BoardRules.Seller(req.SoldAt),
        };
        food.Nutrients.Add(new FoodNutrient { NutrientId = kcalNutrient.NutrientId, AmountPerServing = (decimal)req.Kcal!.Value });
        food.Nutrients.Add(new FoodNutrient { NutrientId = proteinNutrient.NutrientId, AmountPerServing = (decimal)req.Protein!.Value });
        await SetOthersAsync(food, req);
        foreach (var a in picked)
        {
            food.Allergens.Add(new FoodAllergen { AllergyId = a.AllergyId });
        }

        // The seeded rows carry explicit ids, so make sure the id sequence is past them before the insert.
        await SyncSequenceAsync("FoodItem", "FoodId");
        _db.FoodItems.Add(food);
        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(GenericMessage);
        }
        return ApiResult.Success("Dish saved.", await GetBoardAsync());
    }

    /// <summary>
    /// Edit a dish from the sheet: name, category (only when Cat is sent), price (written to the history when it changed),
    /// kcal, protein, allergens and nutrient source.
    /// </summary>
    public async Task<ApiResult> EditDishAsync(int foodId, DishRequest? req, int adminId)
    {
        if (req == null)
        {
            return ApiResult.Fail(GenericMessage);
        }
        var food = await _db.FoodItems
            .Include(f => f.Source)
            .Include(f => f.Nutrients).ThenInclude(n => n.Nutrient)
            .Include(f => f.Allergens)
            .FirstOrDefaultAsync(f => f.FoodId == foodId && f.OwnerUserId == null);
        if (food == null)
        {
            return ApiResult.Fail("That dish is no longer on the board.");
        }

        var name = BoardRules.CleanName(req.Name);
        var taken = await TakenNamesAsync(foodId);
        var nameError = BoardRules.NameError(name, taken);
        if (nameError != null)
        {
            return ApiResult.Fail(nameError, "name");
        }
        // values from the research (P88, 15.7 g) stay valid as long as they are not edited
        var priceError = req.Price == (double)food.Price ? null : BoardRules.PriceError(req.Price, true);
        if (priceError != null)
        {
            return ApiResult.Fail(priceError, "price");
        }
        var wholeError = req.Kcal == AmountOf(food, KcalCode) && req.Protein == AmountOf(food, ProteinCode)
            ? null : BoardRules.WholeError(req.Kcal, req.Protein);
        if (wholeError != null)
        {
            return ApiResult.Fail(wholeError, "kcal");
        }

        FoodCategory? category = null;
        if (!string.IsNullOrWhiteSpace(req.Cat))
        {
            var categoryName = BoardRules.CategoryNameForLabel(req.Cat);
            if (categoryName == null)
            {
                return ApiResult.Fail("Pick a category from the list.", "cat");
            }
            category = await _db.FoodCategories.FirstOrDefaultAsync(c => c.Name == categoryName);
            if (category == null)
            {
                return ApiResult.Fail(GenericMessage);
            }
        }

        var choice = BoardRules.SourceFor(req.Source);
        if (choice == null)
        {
            return ApiResult.Fail("Pick a nutrient source from the list.", "source");
        }

        var otherError = BoardRules.OtherNutrientError(Others(req).Select(x => x.Amount));
        if (otherError != null)
        {
            return ApiResult.Fail(otherError, "nutrients");
        }
        var servingError = BoardRules.ServingError(req.Serving, req.Grams);
        if (servingError != null)
        {
            return ApiResult.Fail(servingError, "serving");
        }
        if (!BoardRules.SellerOk(req.SoldAt))
        {
            return ApiResult.Fail("Pick where the dish is sold from the list.", "soldAt");
        }

        var allergies = await _db.Allergies.ToListAsync();
        var picked = PickAllergies(allergies, req.Allergens);
        if (picked == null)
        {
            return ApiResult.Fail("Pick allergens from the list.", "allergens");
        }

        var nutrients = await _db.Nutrients.Where(n => n.Code == KcalCode || n.Code == ProteinCode).ToListAsync();
        var kcalNutrient = nutrients.FirstOrDefault(n => n.Code == KcalCode);
        var proteinNutrient = nutrients.FirstOrDefault(n => n.Code == ProteinCode);
        if (kcalNutrient == null || proteinNutrient == null)
        {
            return ApiResult.Fail(GenericMessage);
        }

        food.Name = name;
        food.SoldAt = BoardRules.Seller(req.SoldAt);
        food.ServingDescription = BoardRules.Serving(req.Serving);
        food.ServingGrams = (decimal)(req.Grams ?? 0);
        if (category != null)
        {
            food.CategoryId = category.CategoryId;
        }

        // Source: a table is Direct data. "Computed" only moves a dish off a table, a dish that is already computed keeps its source.
        var wantedTable = BoardRules.TableSource(choice.Value.Source);
        var currentTable = BoardRules.TableSource(food.Source.Name);
        if (wantedTable != null && wantedTable != currentTable)
        {
            var src = await FindSourceAsync(wantedTable);
            if (src == null)
            {
                return ApiResult.Fail(GenericMessage);
            }
            food.SourceId = src.SourceId;
            food.DataMethod = "Direct";
        }
        else if (wantedTable == null && currentTable != null)
        {
            var src = await FindSourceAsync(choice.Value.Source);
            if (src == null)
            {
                return ApiResult.Fail(GenericMessage);
            }
            food.SourceId = src.SourceId;
            food.DataMethod = choice.Value.Method;
        }

        SetNutrient(food, kcalNutrient, (decimal)req.Kcal!.Value);
        SetNutrient(food, proteinNutrient, (decimal)req.Protein!.Value);
        await SetOthersAsync(food, req);

        var wanted = picked.Select(a => a.AllergyId).ToList();
        foreach (var old in food.Allergens.Where(x => !wanted.Contains(x.AllergyId)).ToList())
        {
            _db.FoodAllergens.Remove(old);
        }
        foreach (var id in wanted)
        {
            if (!food.Allergens.Any(x => x.AllergyId == id))
            {
                food.Allergens.Add(new FoodAllergen { FoodId = food.FoodId, AllergyId = id });
            }
        }

        var newPrice = (decimal)req.Price!.Value;
        if (newPrice != food.Price)
        {
            ApplyPrice(food, newPrice, adminId);
        }

        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(GenericMessage);
        }
        return ApiResult.Success("Dish saved.", await GetBoardAsync());
    }

    private static (string Code, double? Amount)[] Others(DishRequest req) => new[]
    {
        ("CARB", req.Carbs), ("FAT", req.Fat), ("NA", req.Sodium), ("FE", req.Iron), ("VITA", req.VitA), ("VITC", req.VitC),
    };

    /// <summary>Carbs to vitamin C as sent. No value removes the row, so "not known" never turns into 0.</summary>
    private async Task SetOthersAsync(FoodItem food, DishRequest req)
    {
        var lookup = await _db.Nutrients.ToDictionaryAsync(n => n.Code);
        foreach (var (code, amount) in Others(req))
        {
            if (!lookup.TryGetValue(code, out var nutrient)) continue;
            if (amount != null)
            {
                SetNutrient(food, nutrient, (decimal)amount.Value);
                continue;
            }
            var row = food.Nutrients.FirstOrDefault(n => n.NutrientId == nutrient.NutrientId);
            if (row != null) food.Nutrients.Remove(row);
        }
    }

    private static void SetNutrient(FoodItem food, Nutrient nutrient, decimal amount)
    {
        var row = food.Nutrients.FirstOrDefault(n => n.NutrientId == nutrient.NutrientId);
        if (row == null)
        {
            food.Nutrients.Add(new FoodNutrient { FoodId = food.FoodId, NutrientId = nutrient.NutrientId, AmountPerServing = amount });
        }
        else
        {
            row.AmountPerServing = amount;
        }
    }

    /// <summary>Names a dish cannot take: every other dish's current name and every seeded catalogue name (those stay as keys).</summary>
    private async Task<List<string>> TakenNamesAsync(int? exceptFoodId)
    {
        var except = exceptFoodId ?? -1;
        var names = await _db.FoodItems
            .AsNoTracking()
            .Where(f => f.FoodId != except && f.OwnerUserId == null)
            .Select(f => f.Name)
            .ToListAsync();
        foreach (var pair in SeedNames)
        {
            if (pair.Key != except)
            {
                names.Add(pair.Value);
            }
        }
        return names;
    }

    /// <summary>The Allergy rows for the names sent, or null when any name is not in the lookup. No names means none.</summary>
    private static List<Allergy>? PickAllergies(List<Allergy> all, List<string>? names)
    {
        var picked = new List<Allergy>();
        foreach (var raw in names ?? new List<string>())
        {
            var t = BoardRules.CleanName(raw);
            if (t.Length == 0)
            {
                continue;
            }
            var hit = all.FirstOrDefault(a => string.Equals(a.Name, t, StringComparison.OrdinalIgnoreCase));
            if (hit == null)
            {
                return null;
            }
            if (!picked.Contains(hit))
            {
                picked.Add(hit);
            }
        }
        return picked;
    }

    private async Task<FoodSource?> FindSourceAsync(string name)
    {
        var hit = await _db.FoodSources.FirstOrDefaultAsync(s => s.Name == name);
        if (hit == null && name == "Surveyed")
        {
            hit = await _db.FoodSources.FirstOrDefaultAsync(s => s.Name == "Computed");
        }
        return hit;
    }

    // ---------- on and off ----------

    /// <summary>Switch a dish on or off the board (FoodItem.IsActive). Off dishes stay in the database and the admin list.</summary>
    public async Task<ApiResult> SetActiveAsync(int foodId, bool active)
    {
        var food = await _db.FoodItems.FirstOrDefaultAsync(f => f.FoodId == foodId && f.OwnerUserId == null);
        if (food == null)
        {
            return ApiResult.Fail("That dish is no longer on the board.");
        }
        if (food.IsActive != active)
        {
            food.IsActive = active;
            // back on the board: the old reports are settled
            if (active) await ClearOpenReportsAsync(foodId);
            if (!await TrySaveAsync())
            {
                return ApiResult.Fail(GenericMessage);
            }
        }
        return ApiResult.Success(active ? "Dish is on the board." : "Dish is off the board.", await GetBoardAsync());
    }

    // ---------- allergen lookup ----------

    /// <summary>Add an allergen to the lookup (the Allergy table the profile pages also use).</summary>
    public async Task<ApiResult> AddAllergenAsync(string? rawName)
    {
        var name = BoardRules.CleanName(rawName);
        var existing = await _db.Allergies.AsNoTracking().Select(a => a.Name).ToListAsync();
        var error = BoardRules.AllergenNameError(name, existing);
        if (error != null)
        {
            return ApiResult.Fail(error, "allergen");
        }

        await SyncSequenceAsync("Allergy", "AllergyId");
        _db.Allergies.Add(new Allergy { Name = name });
        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(GenericMessage);
        }
        return ApiResult.Success("Allergen added.", await GetBoardAsync());
    }

    /// <summary>Remove an allergen from the lookup, unless a dish tags it or a student's allergy list holds it.</summary>
    public async Task<ApiResult> RemoveAllergenAsync(string? rawName)
    {
        var name = BoardRules.CleanName(rawName);
        var all = await _db.Allergies.ToListAsync();
        var hit = all.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
        if (hit == null)
        {
            return ApiResult.Fail("That allergen is not in the lookup.", "allergen");
        }
        if (await _db.FoodAllergens.AnyAsync(x => x.AllergyId == hit.AllergyId))
        {
            return ApiResult.Fail(hit.Name + " is in use by a dish and cannot be removed.", "allergen");
        }
        if (await _db.UserAllergies.AnyAsync(x => x.AllergyId == hit.AllergyId))
        {
            return ApiResult.Fail(hit.Name + " is on a student's allergy list and cannot be removed.", "allergen");
        }

        _db.Allergies.Remove(hit);
        if (!await TrySaveAsync())
        {
            return ApiResult.Fail(GenericMessage);
        }
        return ApiResult.Success("Allergen removed.", await GetBoardAsync());
    }

    // ---------- plumbing ----------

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

    /// <summary>
    /// Rows seeded with explicit ids leave the PostgreSQL id sequence at 1, so the first insert would collide.
    /// Moving the sequence to the current maximum is harmless when it is already there. Table and column are constants.
    /// </summary>
    public async Task SyncSequenceAsync(string table, string column)
    {
        try
        {
            var sql = "SELECT setval(pg_get_serial_sequence('\"" + table + "\"', '" + column + "'), " +
                      "(SELECT COALESCE(MAX(\"" + column + "\"), 1) FROM \"" + table + "\"))";
            await _db.Database.ExecuteSqlRawAsync(sql);
        }
        catch (Exception)
        {
            // Not PostgreSQL, or no sequence: the insert below reports any real problem.
        }
    }
}
