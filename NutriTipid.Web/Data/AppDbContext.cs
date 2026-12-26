using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NutriTipid.Web.Data.Entities;
using NutriTipid.Web.Data.Seed;

namespace NutriTipid.Web.Data;

public class AppDbContext : IdentityDbContext<AppUser, AppRole, int>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<ActivityLevel> ActivityLevels => Set<ActivityLevel>();
    public DbSet<HealthCondition> HealthConditions => Set<HealthCondition>();
    public DbSet<Allergy> Allergies => Set<Allergy>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<UserHealthCondition> UserHealthConditions => Set<UserHealthCondition>();
    public DbSet<UserAllergy> UserAllergies => Set<UserAllergy>();
    public DbSet<FoodCategory> FoodCategories => Set<FoodCategory>();
    public DbSet<FoodSource> FoodSources => Set<FoodSource>();
    public DbSet<FoodItem> FoodItems => Set<FoodItem>();
    public DbSet<Nutrient> Nutrients => Set<Nutrient>();
    public DbSet<FoodNutrient> FoodNutrients => Set<FoodNutrient>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<FoodIngredient> FoodIngredients => Set<FoodIngredient>();
    public DbSet<FoodAllergen> FoodAllergens => Set<FoodAllergen>();
    public DbSet<UserHiddenFood> UserHiddenFoods => Set<UserHiddenFood>();
    public DbSet<DayBudget> DayBudgets => Set<DayBudget>();
    public DbSet<DishReport> DishReports => Set<DishReport>();
    public DbSet<MealType> MealTypes => Set<MealType>();
    public DbSet<MealPlan> MealPlans => Set<MealPlan>();
    public DbSet<MealPlanDetail> MealPlanDetails => Set<MealPlanDetail>();
    public DbSet<SwapHistory> SwapHistories => Set<SwapHistory>();
    public DbSet<IntakeLog> IntakeLogs => Set<IntakeLog>();
    public DbSet<ProgressLog> ProgressLogs => Set<ProgressLog>();
    public DbSet<PriceHistory> PriceHistories => Set<PriceHistory>();
    public DbSet<AccessLog> AccessLogs => Set<AccessLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // ---- Identity tables, readable names ----
        builder.Entity<AppUser>(e =>
        {
            e.ToTable("AppUsers");
            e.Property(x => x.UserName).HasMaxLength(100);
            e.Property(x => x.NormalizedUserName).HasMaxLength(100);
            e.Property(x => x.Email).HasMaxLength(100);
            e.Property(x => x.NormalizedEmail).HasMaxLength(100);
            e.Property(x => x.DisplayName).HasMaxLength(100);
            e.Property(x => x.CreatedAt).HasColumnType("timestamp with time zone").HasDefaultValueSql("now()");
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.RemovedAt).HasColumnType("timestamp with time zone");
            e.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("UX_AppUsers_NormalizedEmail");
        });
        builder.Entity<AppRole>(e =>
        {
            e.ToTable("AppRoles");
            e.Property(x => x.Name).HasMaxLength(20);
            e.Property(x => x.NormalizedName).HasMaxLength(20);
        });
        builder.Entity<IdentityUserRole<int>>().ToTable("AppUserRoles");
        builder.Entity<IdentityUserClaim<int>>().ToTable("AppUserClaims");
        builder.Entity<IdentityUserLogin<int>>().ToTable("AppUserLogins");
        builder.Entity<IdentityUserToken<int>>().ToTable("AppUserTokens");
        builder.Entity<IdentityRoleClaim<int>>().ToTable("AppRoleClaims");

        // ---- Lookups ----
        builder.Entity<ActivityLevel>(e =>
        {
            e.ToTable("ActivityLevel");
            e.HasKey(x => x.ActivityLevelId);
            e.Property(x => x.Factor).HasPrecision(3, 2);
            e.HasIndex(x => x.Code).IsUnique();
        });
        builder.Entity<HealthCondition>(e =>
        {
            e.ToTable("HealthCondition");
            e.HasKey(x => x.ConditionId);
            e.HasIndex(x => x.Name).IsUnique();
        });
        builder.Entity<Allergy>(e =>
        {
            e.ToTable("Allergy");
            e.HasKey(x => x.AllergyId);
            e.HasIndex(x => x.Name).IsUnique();
        });
        builder.Entity<MealType>(e =>
        {
            e.ToTable("MealType");
            e.HasKey(x => x.MealTypeId);
            e.HasIndex(x => x.Name).IsUnique();
        });
        builder.Entity<FoodCategory>(e =>
        {
            e.ToTable("FoodCategory");
            e.HasKey(x => x.CategoryId);
            e.HasIndex(x => x.Name).IsUnique();
        });
        builder.Entity<FoodSource>(e =>
        {
            e.ToTable("FoodSource");
            e.HasKey(x => x.SourceId);
            e.HasIndex(x => x.Name).IsUnique();
        });
        builder.Entity<Nutrient>(e =>
        {
            e.ToTable("Nutrient");
            e.HasKey(x => x.NutrientId);
            e.HasIndex(x => x.Code).IsUnique();
        });
        builder.Entity<Ingredient>(e =>
        {
            e.ToTable("Ingredient");
            e.HasKey(x => x.IngredientId);
        });

        // ---- Profile and its junctions ----
        builder.Entity<UserProfile>(e =>
        {
            e.ToTable("UserProfile", t =>
            {
                t.HasCheckConstraint("CK_UserProfile_Age", "\"Age\" > 0");
                t.HasCheckConstraint("CK_UserProfile_Sex", "\"Sex\" IN ('Male', 'Female', 'Other')");
                t.HasCheckConstraint("CK_UserProfile_CalorieGoal", "\"CalorieGoal\" IN ('Lose', 'Maintain', 'Gain')");
            });
            e.HasKey(x => x.ProfileId);
            e.Property(x => x.HeightCm).HasPrecision(5, 2);
            e.Property(x => x.WeightKg).HasPrecision(5, 2);
            e.Property(x => x.TargetKg).HasPrecision(5, 2);
            e.Property(x => x.DailyBudget).HasPrecision(6, 2);
            e.Property(x => x.ClinicAccess).HasDefaultValue(false);
            e.Property(x => x.StudyConsent).HasDefaultValue(false);
            e.HasIndex(x => x.StudyCode).IsUnique();
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasOne(x => x.User).WithOne(u => u.Profile)
                .HasForeignKey<UserProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ActivityLevel).WithMany(a => a.UserProfiles)
                .HasForeignKey(x => x.ActivityLevelId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserHealthCondition>(e =>
        {
            e.ToTable("UserHealthCondition");
            e.HasKey(x => new { x.ProfileId, x.ConditionId });
            e.HasOne(x => x.Profile).WithMany(p => p.HealthConditions)
                .HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Condition).WithMany(c => c.UserHealthConditions)
                .HasForeignKey(x => x.ConditionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserAllergy>(e =>
        {
            e.ToTable("UserAllergy");
            e.HasKey(x => new { x.ProfileId, x.AllergyId });
            e.HasOne(x => x.Profile).WithMany(p => p.Allergies)
                .HasForeignKey(x => x.ProfileId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Allergy).WithMany(a => a.UserAllergies)
                .HasForeignKey(x => x.AllergyId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---- Food ----
        builder.Entity<FoodItem>(e =>
        {
            e.ToTable("FoodItem", t =>
            {
                t.HasCheckConstraint("CK_FoodItem_Price", "\"Price\" >= 0");
                t.HasCheckConstraint("CK_FoodItem_DataMethod", "\"DataMethod\" IN ('Direct', 'Computed', 'Estimate')");
                t.HasCheckConstraint("CK_FoodItem_SoldAt", "\"SoldAt\" IN ('Canteen', 'Carinderia', 'Both')");
            });
            e.HasKey(x => x.FoodId);
            e.Property(x => x.ServingQty).HasPrecision(6, 2);
            e.Property(x => x.ServingGrams).HasPrecision(6, 1);
            e.Property(x => x.Price).HasPrecision(6, 2);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            // Board dish names are unique; students' own foods (OwnerUserId set) may repeat a name.
            e.HasIndex(x => x.Name).IsUnique().HasFilter("\"OwnerUserId\" IS NULL");
            e.HasIndex(x => x.OwnerUserId);
            e.HasOne(x => x.Owner).WithMany()
                .HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany(c => c.FoodItems)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Source).WithMany(s => s.FoodItems)
                .HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FoodNutrient>(e =>
        {
            e.ToTable("FoodNutrient", t => t.HasCheckConstraint("CK_FoodNutrient_Amount", "\"AmountPerServing\" >= 0"));
            e.HasKey(x => new { x.FoodId, x.NutrientId });
            e.Property(x => x.AmountPerServing).HasPrecision(8, 3);
            e.HasOne(x => x.Food).WithMany(f => f.Nutrients)
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Nutrient).WithMany(n => n.FoodNutrients)
                .HasForeignKey(x => x.NutrientId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FoodIngredient>(e =>
        {
            e.ToTable("FoodIngredient");
            e.HasKey(x => new { x.FoodId, x.IngredientId });
            e.Property(x => x.Qty).HasPrecision(8, 3);
            e.HasOne(x => x.Food).WithMany(f => f.Ingredients)
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Ingredient).WithMany(i => i.FoodIngredients)
                .HasForeignKey(x => x.IngredientId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FoodAllergen>(e =>
        {
            e.ToTable("FoodAllergen");
            e.HasKey(x => new { x.FoodId, x.AllergyId });
            e.HasOne(x => x.Food).WithMany(f => f.Allergens)
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Allergy).WithMany(a => a.FoodAllergens)
                .HasForeignKey(x => x.AllergyId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UserHiddenFood>(e =>
        {
            e.ToTable("UserHiddenFood");
            e.HasKey(x => new { x.UserId, x.FoodId });
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Food).WithMany()
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DayBudget>(e =>
        {
            e.ToTable("DayBudget", t => t.HasCheckConstraint("CK_DayBudget_Amount", "\"Amount\" >= 0"));
            e.HasKey(x => new { x.UserId, x.BudgetDate });
            e.Property(x => x.Amount).HasPrecision(8, 2);
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DishReport>(e =>
        {
            e.ToTable("DishReport");
            e.HasKey(x => x.ReportId);
            e.Property(x => x.ClearedAt).HasColumnType("timestamp with time zone");
            // one report per student, dish and day
            e.HasIndex(x => new { x.UserId, x.FoodId, x.ReportDate }).IsUnique();
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Food).WithMany()
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---- Plans, tracker, audit ----
        builder.Entity<MealPlan>(e =>
        {
            e.ToTable("MealPlan", t =>
            {
                t.HasCheckConstraint("CK_MealPlan_Dates", "\"EndDate\" >= \"StartDate\"");
                t.HasCheckConstraint("CK_MealPlan_Score", "\"AvgFnriScore\" >= 0 AND \"AvgFnriScore\" <= 100");
                t.HasCheckConstraint("CK_MealPlan_Status", "\"Status\" IN ('Active', 'Archived')");
            });
            e.HasKey(x => x.PlanId);
            e.Property(x => x.TotalCost).HasPrecision(8, 2);
            e.Property(x => x.AvgFnriScore).HasPrecision(5, 2);
            e.Property(x => x.CreatedAt).HasColumnType("timestamp with time zone").HasDefaultValueSql("now()");
            e.Property(x => x.ExtraRice).HasDefaultValue(false);
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.User).WithMany(u => u.MealPlans)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<MealPlanDetail>(e =>
        {
            e.ToTable("MealPlanDetail", t =>
            {
                t.HasCheckConstraint("CK_MealPlanDetail_DayNo", "\"DayNo\" BETWEEN 1 AND 7");
                t.HasCheckConstraint("CK_MealPlanDetail_Amounts", "\"Servings\" > 0 AND \"Cost\" >= 0");
            });
            e.HasKey(x => x.DetailId);
            e.Property(x => x.Servings).HasPrecision(6, 2);
            e.Property(x => x.Cost).HasPrecision(8, 2);
            e.Property(x => x.Kept).HasDefaultValue(false);
            e.HasIndex(x => x.PlanId);
            e.HasOne(x => x.Plan).WithMany(p => p.Details)
                .HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.MealType).WithMany(m => m.MealPlanDetails)
                .HasForeignKey(x => x.MealTypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Food).WithMany()
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SwapHistory>(e =>
        {
            e.ToTable("SwapHistory");
            e.HasKey(x => x.SwapId);
            e.Property(x => x.CostDiff).HasPrecision(8, 2);
            e.Property(x => x.CreatedAt).HasColumnType("timestamp with time zone").HasDefaultValueSql("now()");
            e.HasOne(x => x.User).WithMany(u => u.Swaps)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Detail).WithMany(d => d.Swaps)
                .HasForeignKey(x => x.DetailId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.OriginalFood).WithMany()
                .HasForeignKey(x => x.OriginalFoodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SuggestedFood).WithMany()
                .HasForeignKey(x => x.SuggestedFoodId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<IntakeLog>(e =>
        {
            e.ToTable("IntakeLog", t => t.HasCheckConstraint("CK_IntakeLog_Amounts", "\"Servings\" > 0 AND \"ActualCost\" >= 0"));
            e.HasKey(x => x.LogId);
            e.Property(x => x.Servings).HasPrecision(6, 2);
            e.Property(x => x.ActualCost).HasPrecision(8, 2);
            e.HasIndex(x => new { x.UserId, x.LogDate });
            // one record per planned item a day, so a double tap cannot count a meal twice
            e.HasIndex(x => new { x.UserId, x.LogDate, x.PlanSlot, x.FoodId }).IsUnique().HasFilter("\"PlanSlot\" IS NOT NULL");
            e.HasOne(x => x.User).WithMany(u => u.IntakeLogs)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.MealType).WithMany(m => m.IntakeLogs)
                .HasForeignKey(x => x.MealTypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Food).WithMany()
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ProgressLog>(e =>
        {
            e.ToTable("ProgressLog");
            e.HasKey(x => x.ProgressId);
            e.Property(x => x.WeightKg).HasPrecision(5, 2);
            e.HasIndex(x => new { x.UserId, x.LogDate }).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.ProgressLogs)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PriceHistory>(e =>
        {
            e.ToTable("PriceHistory", t => t.HasCheckConstraint("CK_PriceHistory_Prices", "\"OldPrice\" >= 0 AND \"NewPrice\" >= 0"));
            e.HasKey(x => x.PriceId);
            e.Property(x => x.OldPrice).HasPrecision(6, 2);
            e.Property(x => x.NewPrice).HasPrecision(6, 2);
            e.Property(x => x.UpdatedAt).HasColumnType("timestamp with time zone").HasDefaultValueSql("now()");
            e.HasOne(x => x.Food).WithMany(f => f.PriceHistory)
                .HasForeignKey(x => x.FoodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.UpdatedByUser).WithMany(u => u.PriceChanges)
                .HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AccessLog>(e =>
        {
            e.ToTable("AccessLog");
            e.HasKey(x => x.AccessId);
            e.Property(x => x.AccessedAt).HasColumnType("timestamp with time zone").HasDefaultValueSql("now()");
            e.HasOne(x => x.Viewer).WithMany(u => u.ViewsMade)
                .HasForeignKey(x => x.ViewerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ViewedUser).WithMany(u => u.ViewsReceived)
                .HasForeignKey(x => x.ViewedUserId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---- Static seed data ----
        builder.Entity<ActivityLevel>().HasData(LookupSeed.ActivityLevels);
        builder.Entity<HealthCondition>().HasData(LookupSeed.HealthConditions);
        builder.Entity<Allergy>().HasData(LookupSeed.Allergies);
        builder.Entity<MealType>().HasData(LookupSeed.MealTypes);
        builder.Entity<FoodCategory>().HasData(LookupSeed.FoodCategories);
        builder.Entity<FoodSource>().HasData(LookupSeed.FoodSources);
        builder.Entity<Nutrient>().HasData(LookupSeed.Nutrients);
        builder.Entity<FoodItem>().HasData(FoodSeed.FoodItems);
        builder.Entity<FoodNutrient>().HasData(FoodSeed.FoodNutrients);
        builder.Entity<FoodAllergen>().HasData(FoodSeed.FoodAllergens);
    }
}
