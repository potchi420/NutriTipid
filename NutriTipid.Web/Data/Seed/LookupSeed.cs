using NutriTipid.Web.Data.Entities;

namespace NutriTipid.Web.Data.Seed;

/// <summary>
/// Static lookup rows with fixed ids. Ids are referenced by FoodSeed.cs, so do not renumber them.
/// </summary>
public static class LookupSeed
{
    // Factors and labels match the profiler and onboarding dropdowns.
    public static readonly ActivityLevel[] ActivityLevels =
    {
        new() { ActivityLevelId = 1, Code = "SEDENTARY", Name = "Sedentary (office job)", Factor = 1.2m },
        new() { ActivityLevelId = 2, Code = "LIGHT", Name = "Light Exercise (1-2 days/week)", Factor = 1.375m },
        new() { ActivityLevelId = 3, Code = "MODERATE", Name = "Moderate Exercise (3-5 days/week)", Factor = 1.55m },
        new() { ActivityLevelId = 4, Code = "HEAVY", Name = "Heavy Exercise (6-7 days/week)", Factor = 1.725m },
        new() { ActivityLevelId = 5, Code = "ATHLETE", Name = "Athlete (2x per day)", Factor = 1.9m },
    };

    // What the profiler offers, besides "None" (simply no row). 4 to 7 follow the dietitian's referral list.
    public static readonly HealthCondition[] HealthConditions =
    {
        new() { ConditionId = 1, Name = "Hypertension", SolverAction = "SODIUM_CAP_TIGHTEN" },
        new() { ConditionId = 2, Name = "Diabetes", SolverAction = "BLOCK_GOAL_CHANGE" },
        new() { ConditionId = 3, Name = "Anemia", SolverAction = "MAINTAIN_IRON_BOOST" },
        new() { ConditionId = 4, Name = "Kidney disease", SolverAction = "BLOCK_GOAL_CHANGE" },
        new() { ConditionId = 5, Name = "Heart disease", SolverAction = "BLOCK_GOAL_CHANGE" },
        new() { ConditionId = 6, Name = "Fatty liver", SolverAction = "BLOCK_GOAL_CHANGE" },
        new() { ConditionId = 7, Name = "Another serious illness", SolverAction = "BLOCK_GOAL_CHANGE" },
    };

    // The seven allergen groups from profile.js, in display order.
    public static readonly Allergy[] Allergies =
    {
        new() { AllergyId = 1, Name = "Shellfish" },
        new() { AllergyId = 2, Name = "Fish" },
        new() { AllergyId = 3, Name = "Egg" },
        new() { AllergyId = 4, Name = "Milk" },
        new() { AllergyId = 5, Name = "Peanut" },
        new() { AllergyId = 6, Name = "Wheat" },
        new() { AllergyId = 7, Name = "Soy" },
    };

    public static readonly MealType[] MealTypes =
    {
        new() { MealTypeId = 1, Name = "Breakfast" },
        new() { MealTypeId = 2, Name = "Lunch" },
        new() { MealTypeId = 3, Name = "Dinner" },
        new() { MealTypeId = 4, Name = "Snack" },
    };

    // The six category keys used by foods.js: rice, egg, veggie, ulam, seafood, snack.
    public static readonly FoodCategory[] FoodCategories =
    {
        new() { CategoryId = 1, Name = "Rice meal" },
        new() { CategoryId = 2, Name = "Egg" },
        new() { CategoryId = 3, Name = "Vegetable" },
        new() { CategoryId = 4, Name = "Ulam" },
        new() { CategoryId = 5, Name = "Seafood" },
        new() { CategoryId = 6, Name = "Snack" },
    };

    // First five come from the data dictionary. Estimate is added for the one dish with no source value.
    public static readonly FoodSource[] FoodSources =
    {
        new() { SourceId = 1, Name = "FNRI" },
        new() { SourceId = 2, Name = "PhilFCT" },
        new() { SourceId = 3, Name = "USDA" },
        new() { SourceId = 4, Name = "Computed" },
        new() { SourceId = 5, Name = "Surveyed" },
        new() { SourceId = 6, Name = "Estimate" },
    };

    // Values are per serving. Sodium in mg, vitamin A in ug RAE.
    public static readonly Nutrient[] Nutrients =
    {
        new() { NutrientId = 1, Code = "KCAL", Name = "Energy", Unit = "kcal" },
        new() { NutrientId = 2, Code = "PROT", Name = "Protein", Unit = "g" },
        new() { NutrientId = 3, Code = "CARB", Name = "Carbohydrate", Unit = "g" },
        new() { NutrientId = 4, Code = "FAT", Name = "Fat", Unit = "g" },
        new() { NutrientId = 5, Code = "NA", Name = "Sodium", Unit = "mg" },
        new() { NutrientId = 6, Code = "FE", Name = "Iron", Unit = "mg" },
        new() { NutrientId = 7, Code = "VITA", Name = "Vitamin A", Unit = "ug RAE" },
        new() { NutrientId = 8, Code = "VITC", Name = "Vitamin C", Unit = "mg" },
    };
}
