using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NutriTipid.Web.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ActivityLevel",
                columns: table => new
                {
                    ActivityLevelId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Factor = table.Column<decimal>(type: "numeric(3,2)", precision: 3, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivityLevel", x => x.ActivityLevelId);
                });

            migrationBuilder.CreateTable(
                name: "Allergy",
                columns: table => new
                {
                    AllergyId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Allergy", x => x.AllergyId);
                });

            migrationBuilder.CreateTable(
                name: "AppRoles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    NormalizedName = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppUsers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    RemovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UserName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FoodCategory",
                columns: table => new
                {
                    CategoryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodCategory", x => x.CategoryId);
                });

            migrationBuilder.CreateTable(
                name: "FoodSource",
                columns: table => new
                {
                    SourceId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodSource", x => x.SourceId);
                });

            migrationBuilder.CreateTable(
                name: "HealthCondition",
                columns: table => new
                {
                    ConditionId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SolverAction = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HealthCondition", x => x.ConditionId);
                });

            migrationBuilder.CreateTable(
                name: "Ingredient",
                columns: table => new
                {
                    IngredientId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ingredient", x => x.IngredientId);
                });

            migrationBuilder.CreateTable(
                name: "MealType",
                columns: table => new
                {
                    MealTypeId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MealType", x => x.MealTypeId);
                });

            migrationBuilder.CreateTable(
                name: "Nutrient",
                columns: table => new
                {
                    NutrientId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Unit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Nutrient", x => x.NutrientId);
                });

            migrationBuilder.CreateTable(
                name: "AppRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<int>(type: "integer", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppRoleClaims_AppRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AppRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AccessLog",
                columns: table => new
                {
                    AccessId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ViewerId = table.Column<int>(type: "integer", nullable: false),
                    ViewedUserId = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    AccessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessLog", x => x.AccessId);
                    table.ForeignKey(
                        name: "FK_AccessLog_AppUsers_ViewedUserId",
                        column: x => x.ViewedUserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccessLog_AppUsers_ViewerId",
                        column: x => x.ViewerId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppUserClaims_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AppUserLogins_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppUserRoles",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    RoleId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AppUserRoles_AppRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AppRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AppUserRoles_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppUserTokens",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AppUserTokens_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MealPlan",
                columns: table => new
                {
                    PlanId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalCost = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    AvgFnriScore = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MealPlan", x => x.PlanId);
                    table.CheckConstraint("CK_MealPlan_Dates", "\"EndDate\" >= \"StartDate\"");
                    table.CheckConstraint("CK_MealPlan_Score", "\"AvgFnriScore\" >= 0 AND \"AvgFnriScore\" <= 100");
                    table.CheckConstraint("CK_MealPlan_Status", "\"Status\" IN ('Active', 'Archived')");
                    table.ForeignKey(
                        name: "FK_MealPlan_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgressLog",
                columns: table => new
                {
                    ProgressId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    LogDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WeightKg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Notes = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgressLog", x => x.ProgressId);
                    table.ForeignKey(
                        name: "FK_ProgressLog_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserProfile",
                columns: table => new
                {
                    ProfileId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Age = table.Column<int>(type: "integer", nullable: false),
                    Sex = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    HeightCm = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    WeightKg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    TargetKg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    ActivityLevelId = table.Column<int>(type: "integer", nullable: false),
                    DailyBudget = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    CalorieGoal = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CalorieTarget = table.Column<int>(type: "integer", nullable: false),
                    ClinicAccess = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserProfile", x => x.ProfileId);
                    table.CheckConstraint("CK_UserProfile_Age", "\"Age\" > 0");
                    table.CheckConstraint("CK_UserProfile_CalorieGoal", "\"CalorieGoal\" IN ('Lose', 'Maintain', 'Gain')");
                    table.CheckConstraint("CK_UserProfile_Sex", "\"Sex\" IN ('Male', 'Female', 'Other')");
                    table.ForeignKey(
                        name: "FK_UserProfile_ActivityLevel_ActivityLevelId",
                        column: x => x.ActivityLevelId,
                        principalTable: "ActivityLevel",
                        principalColumn: "ActivityLevelId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserProfile_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FoodItem",
                columns: table => new
                {
                    FoodId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CategoryId = table.Column<int>(type: "integer", nullable: false),
                    ServingQty = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    ServingUnit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ServingGrams = table.Column<decimal>(type: "numeric(6,1)", precision: 6, scale: 1, nullable: false),
                    DataMethod = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    SourceId = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    ServingDescription = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SourceRefs = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodItem", x => x.FoodId);
                    table.CheckConstraint("CK_FoodItem_DataMethod", "\"DataMethod\" IN ('Direct', 'Computed', 'Estimate')");
                    table.CheckConstraint("CK_FoodItem_Price", "\"Price\" >= 0");
                    table.ForeignKey(
                        name: "FK_FoodItem_FoodCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "FoodCategory",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FoodItem_FoodSource_SourceId",
                        column: x => x.SourceId,
                        principalTable: "FoodSource",
                        principalColumn: "SourceId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserAllergy",
                columns: table => new
                {
                    ProfileId = table.Column<int>(type: "integer", nullable: false),
                    AllergyId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAllergy", x => new { x.ProfileId, x.AllergyId });
                    table.ForeignKey(
                        name: "FK_UserAllergy_Allergy_AllergyId",
                        column: x => x.AllergyId,
                        principalTable: "Allergy",
                        principalColumn: "AllergyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserAllergy_UserProfile_ProfileId",
                        column: x => x.ProfileId,
                        principalTable: "UserProfile",
                        principalColumn: "ProfileId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserHealthCondition",
                columns: table => new
                {
                    ProfileId = table.Column<int>(type: "integer", nullable: false),
                    ConditionId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserHealthCondition", x => new { x.ProfileId, x.ConditionId });
                    table.ForeignKey(
                        name: "FK_UserHealthCondition_HealthCondition_ConditionId",
                        column: x => x.ConditionId,
                        principalTable: "HealthCondition",
                        principalColumn: "ConditionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserHealthCondition_UserProfile_ProfileId",
                        column: x => x.ProfileId,
                        principalTable: "UserProfile",
                        principalColumn: "ProfileId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FoodAllergen",
                columns: table => new
                {
                    FoodId = table.Column<int>(type: "integer", nullable: false),
                    AllergyId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodAllergen", x => new { x.FoodId, x.AllergyId });
                    table.ForeignKey(
                        name: "FK_FoodAllergen_Allergy_AllergyId",
                        column: x => x.AllergyId,
                        principalTable: "Allergy",
                        principalColumn: "AllergyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FoodAllergen_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FoodIngredient",
                columns: table => new
                {
                    FoodId = table.Column<int>(type: "integer", nullable: false),
                    IngredientId = table.Column<int>(type: "integer", nullable: false),
                    Qty = table.Column<decimal>(type: "numeric(8,3)", precision: 8, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodIngredient", x => new { x.FoodId, x.IngredientId });
                    table.ForeignKey(
                        name: "FK_FoodIngredient_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FoodIngredient_Ingredient_IngredientId",
                        column: x => x.IngredientId,
                        principalTable: "Ingredient",
                        principalColumn: "IngredientId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FoodNutrient",
                columns: table => new
                {
                    FoodId = table.Column<int>(type: "integer", nullable: false),
                    NutrientId = table.Column<int>(type: "integer", nullable: false),
                    AmountPerServing = table.Column<decimal>(type: "numeric(8,3)", precision: 8, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodNutrient", x => new { x.FoodId, x.NutrientId });
                    table.CheckConstraint("CK_FoodNutrient_Amount", "\"AmountPerServing\" >= 0");
                    table.ForeignKey(
                        name: "FK_FoodNutrient_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FoodNutrient_Nutrient_NutrientId",
                        column: x => x.NutrientId,
                        principalTable: "Nutrient",
                        principalColumn: "NutrientId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IntakeLog",
                columns: table => new
                {
                    LogId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    LogDate = table.Column<DateOnly>(type: "date", nullable: false),
                    MealTypeId = table.Column<int>(type: "integer", nullable: false),
                    FoodId = table.Column<int>(type: "integer", nullable: false),
                    Servings = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    ActualCost = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntakeLog", x => x.LogId);
                    table.CheckConstraint("CK_IntakeLog_Amounts", "\"Servings\" > 0 AND \"ActualCost\" >= 0");
                    table.ForeignKey(
                        name: "FK_IntakeLog_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntakeLog_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IntakeLog_MealType_MealTypeId",
                        column: x => x.MealTypeId,
                        principalTable: "MealType",
                        principalColumn: "MealTypeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MealPlanDetail",
                columns: table => new
                {
                    DetailId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlanId = table.Column<int>(type: "integer", nullable: false),
                    DayNo = table.Column<int>(type: "integer", nullable: false),
                    MealTypeId = table.Column<int>(type: "integer", nullable: false),
                    FoodId = table.Column<int>(type: "integer", nullable: false),
                    Servings = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    Cost = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MealPlanDetail", x => x.DetailId);
                    table.CheckConstraint("CK_MealPlanDetail_Amounts", "\"Servings\" > 0 AND \"Cost\" >= 0");
                    table.CheckConstraint("CK_MealPlanDetail_DayNo", "\"DayNo\" BETWEEN 1 AND 7");
                    table.ForeignKey(
                        name: "FK_MealPlanDetail_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MealPlanDetail_MealPlan_PlanId",
                        column: x => x.PlanId,
                        principalTable: "MealPlan",
                        principalColumn: "PlanId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MealPlanDetail_MealType_MealTypeId",
                        column: x => x.MealTypeId,
                        principalTable: "MealType",
                        principalColumn: "MealTypeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PriceHistory",
                columns: table => new
                {
                    PriceId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FoodId = table.Column<int>(type: "integer", nullable: false),
                    OldPrice = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    NewPrice = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    UpdatedBy = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceHistory", x => x.PriceId);
                    table.CheckConstraint("CK_PriceHistory_Prices", "\"OldPrice\" >= 0 AND \"NewPrice\" >= 0");
                    table.ForeignKey(
                        name: "FK_PriceHistory_AppUsers_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PriceHistory_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SwapHistory",
                columns: table => new
                {
                    SwapId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    DetailId = table.Column<int>(type: "integer", nullable: true),
                    OriginalFoodId = table.Column<int>(type: "integer", nullable: false),
                    SuggestedFoodId = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CostDiff = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    Accepted = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SwapHistory", x => x.SwapId);
                    table.ForeignKey(
                        name: "FK_SwapHistory_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapHistory_FoodItem_OriginalFoodId",
                        column: x => x.OriginalFoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapHistory_FoodItem_SuggestedFoodId",
                        column: x => x.SuggestedFoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SwapHistory_MealPlanDetail_DetailId",
                        column: x => x.DetailId,
                        principalTable: "MealPlanDetail",
                        principalColumn: "DetailId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "ActivityLevel",
                columns: new[] { "ActivityLevelId", "Code", "Factor", "Name" },
                values: new object[,]
                {
                    { 1, "SEDENTARY", 1.2m, "Sedentary (office job)" },
                    { 2, "LIGHT", 1.375m, "Light Exercise (1-2 days/week)" },
                    { 3, "MODERATE", 1.55m, "Moderate Exercise (3-5 days/week)" },
                    { 4, "HEAVY", 1.725m, "Heavy Exercise (6-7 days/week)" },
                    { 5, "ATHLETE", 1.9m, "Athlete (2x per day)" }
                });

            migrationBuilder.InsertData(
                table: "Allergy",
                columns: new[] { "AllergyId", "Name" },
                values: new object[,]
                {
                    { 1, "Shellfish" },
                    { 2, "Fish" },
                    { 3, "Egg" },
                    { 4, "Milk" },
                    { 5, "Peanut" },
                    { 6, "Wheat" },
                    { 7, "Soy" }
                });

            migrationBuilder.InsertData(
                table: "FoodCategory",
                columns: new[] { "CategoryId", "Name" },
                values: new object[,]
                {
                    { 1, "Rice meal" },
                    { 2, "Egg" },
                    { 3, "Vegetable" },
                    { 4, "Ulam" },
                    { 5, "Seafood" },
                    { 6, "Snack" }
                });

            migrationBuilder.InsertData(
                table: "FoodSource",
                columns: new[] { "SourceId", "Name" },
                values: new object[,]
                {
                    { 1, "FNRI" },
                    { 2, "PhilFCT" },
                    { 3, "USDA" },
                    { 4, "Computed" },
                    { 5, "Surveyed" },
                    { 6, "Estimate" }
                });

            migrationBuilder.InsertData(
                table: "HealthCondition",
                columns: new[] { "ConditionId", "Name", "SolverAction" },
                values: new object[,]
                {
                    { 1, "Hypertension", "SODIUM_CAP_TIGHTEN" },
                    { 2, "Diabetes", "BLOCK_GOAL_CHANGE" },
                    { 3, "Anemia", "MAINTAIN_IRON_BOOST" }
                });

            migrationBuilder.InsertData(
                table: "MealType",
                columns: new[] { "MealTypeId", "Name" },
                values: new object[,]
                {
                    { 1, "Breakfast" },
                    { 2, "Lunch" },
                    { 3, "Dinner" },
                    { 4, "Snack" }
                });

            migrationBuilder.InsertData(
                table: "Nutrient",
                columns: new[] { "NutrientId", "Code", "Name", "Unit" },
                values: new object[,]
                {
                    { 1, "KCAL", "Energy", "kcal" },
                    { 2, "PROT", "Protein", "g" },
                    { 3, "CARB", "Carbohydrate", "g" },
                    { 4, "FAT", "Fat", "g" },
                    { 5, "NA", "Sodium", "mg" },
                    { 6, "FE", "Iron", "mg" },
                    { 7, "VITA", "Vitamin A", "ug RAE" },
                    { 8, "VITC", "Vitamin C", "mg" }
                });

            migrationBuilder.InsertData(
                table: "FoodItem",
                columns: new[] { "FoodId", "CategoryId", "DataMethod", "IsActive", "Name", "Notes", "Price", "ServingDescription", "ServingGrams", "ServingQty", "ServingUnit", "SourceId", "SourceRefs" },
                values: new object[,]
                {
                    { 1, 1, "Direct", true, "Plain rice", null, 12.00m, "1 cup cooked (typical carinderia serving)", 160.0m, 1.00m, "cup", 2, "PhilFCT A020 (Rice, well-milled, boiled)" },
                    { 2, 1, "Computed", true, "Lugaw", null, 20.00m, "1 bowl (plain rice porridge)", 300.0m, 1.00m, "bowl", 4, "PhilFCT A019 (https://i.fnri.dost.gov.ph/fct/library/report/2981); N019 (https://i.fnri.dost.gov.ph/fct/library/report/4342)" },
                    { 3, 1, "Computed", true, "Lugaw with egg", null, 30.00m, "1 bowl lugaw 300 g + 1 boiled egg 50 g", 350.0m, 1.00m, "bowl", 4, "PhilFCT A019 (https://i.fnri.dost.gov.ph/fct/library/report/2981); N019 (https://i.fnri.dost.gov.ph/fct/library/report/4342); H004 (https://i.fnri.dost.gov.ph/fct/library/report/4216)" },
                    { 4, 1, "Direct", true, "Arroz caldo", null, 30.00m, "1 bowl (chicken rice porridge)", 300.0m, 1.00m, "bowl", 2, "PhilFCT R011 Rice gruel w/ chicken (arroz caldo) (https://i.fnri.dost.gov.ph/fct/library/report/4431)" },
                    { 5, 1, "Computed", true, "Pancit guisado", null, 40.00m, "1 serving (~1 cup sauteed noodles)", 200.0m, 1.00m, "serving", 4, "A137 (https://i.fnri.dost.gov.ph/fct/library/report/3099); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); G113 (https://i.fnri.dost.gov.ph/fct/library/report/4093); D035 (https://i.fnri.dost.gov.ph/fct/library/report/3314); D039 (https://i.fnri.dost.gov.ph/fct/library/report/3318); D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); D087 (https://i.fnri.dost.gov.ph/fct/library/report/3366); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 6, 2, "Direct", true, "Boiled egg", null, 15.00m, "1 piece (50 g edible)", 50.0m, 1.00m, "piece", 2, "PhilFCT H004 Egg, chicken, whole, boiled (https://i.fnri.dost.gov.ph/fct/library/report/4216)" },
                    { 7, 2, "Computed", true, "Fried egg", null, 18.00m, "1 piece (50 g egg + oil)", 55.0m, 1.00m, "piece", 4, "PhilFCT H003 (https://i.fnri.dost.gov.ph/fct/library/report/4215); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269)" },
                    { 8, 3, "Computed", true, "Adobong kangkong", null, 25.00m, "1 serving (~150 g incl. sauce)", 150.0m, 1.00m, "serving", 4, "D243 (https://i.fnri.dost.gov.ph/fct/library/report/3522); D087 (https://i.fnri.dost.gov.ph/fct/library/report/3366); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 9, 3, "Computed", true, "Ginisang monggo", null, 30.00m, "1 serving (~150 g with broth)", 150.0m, 1.00m, "serving", 4, "C028 (https://i.fnri.dost.gov.ph/fct/library/report/3238); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); D095 (https://i.fnri.dost.gov.ph/fct/library/report/3374); D087 (https://i.fnri.dost.gov.ph/fct/library/report/3366); D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); D257 (https://i.fnri.dost.gov.ph/fct/library/report/3536); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 10, 3, "Computed", true, "Chopsuey", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 35.00m, "1 serving (~150 g with sauce)", 150.0m, 1.00m, "serving", 4, "D035 (https://i.fnri.dost.gov.ph/fct/library/report/3314); D039 (https://i.fnri.dost.gov.ph/fct/library/report/3318); D050 (https://i.fnri.dost.gov.ph/fct/library/report/3329); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); G113 (https://i.fnri.dost.gov.ph/fct/library/report/4093); D087 (https://i.fnri.dost.gov.ph/fct/library/report/3366); D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); A110 (https://i.fnri.dost.gov.ph/fct/library/report/3072); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 11, 3, "Computed", true, "Ginisang langka", null, 35.00m, "1 serving (~150 g)", 150.0m, 1.00m, "serving", 4, "D104 Jackfruit fruit unripe (Juan Nutrisyon mirror of PhilFCT; report page 3383 unreachable); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); D087; D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); D257 (https://i.fnri.dost.gov.ph/fct/library/report/3536); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 12, 3, "Computed", true, "Pinakbet", null, 50.00m, "1 serving (~150 g)", 150.0m, 1.00m, "serving", 4, "D225 (https://i.fnri.dost.gov.ph/fct/library/report/3504); D073 (https://i.fnri.dost.gov.ph/fct/library/report/3352); D139 (https://i.fnri.dost.gov.ph/fct/library/report/3418); D018 (https://i.fnri.dost.gov.ph/fct/library/report/3297); D232 (https://i.fnri.dost.gov.ph/fct/library/report/3511); D257 (https://i.fnri.dost.gov.ph/fct/library/report/3536); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); D087; D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); N010 Bagoong padas (https://i.fnri.dost.gov.ph/fct/library/report/4333); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269)" },
                    { 13, 3, "Computed", true, "Laing", null, 50.00m, "1 serving (~150 g)", 150.0m, 1.00m, "serving", 4, "D253 (https://i.fnri.dost.gov.ph/fct/library/report/3532); K002 (https://i.fnri.dost.gov.ph/fct/library/report/4262); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); D087; D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); D164 (https://i.fnri.dost.gov.ph/fct/library/report/3443); N010 (https://i.fnri.dost.gov.ph/fct/library/report/4333)" },
                    { 14, 3, "Computed", true, "Tortang talong", null, 30.00m, "1 piece (~150 g cooked)", 150.0m, 1.00m, "piece", 4, "D073 (https://i.fnri.dost.gov.ph/fct/library/report/3352); H003 (https://i.fnri.dost.gov.ph/fct/library/report/4215); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N019 (https://i.fnri.dost.gov.ph/fct/library/report/4342)" },
                    { 15, 3, "Computed", true, "Ensaladang pipino", null, 20.00m, "1 serving (~120 g salad, vinegar dressing)", 120.0m, 1.00m, "serving", 4, "D069 (https://i.fnri.dost.gov.ph/fct/library/report/3348); D257 (https://i.fnri.dost.gov.ph/fct/library/report/3536); D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); N019 (https://i.fnri.dost.gov.ph/fct/library/report/4342); M043 (https://i.fnri.dost.gov.ph/fct/library/report/4314)" },
                    { 16, 3, "Computed", true, "Ginataang kalabasa", null, 35.00m, "1 serving (~150 g)", 150.0m, 1.00m, "serving", 4, "D225 (https://i.fnri.dost.gov.ph/fct/library/report/3504); D232 (https://i.fnri.dost.gov.ph/fct/library/report/3511); K002 (https://i.fnri.dost.gov.ph/fct/library/report/4262); G113 (https://i.fnri.dost.gov.ph/fct/library/report/4093); D087; D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 17, 4, "Computed", true, "Pork tinola", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 45.00m, "1 serving with broth", 350.0m, 1.00m, "serving", 4, "D143; F157; K008" },
                    { 18, 4, "Computed", true, "Pork sinigang", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 55.00m, "1 serving with broth", 350.0m, 1.00m, "serving", 4, "D143; F157; K008" },
                    { 19, 4, "Computed", true, "Chicken adobo", null, 50.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "F091; F093; K008; N027" },
                    { 20, 4, "Computed", true, "Pork menudo", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 50.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D039; D143; F157; F174; K008; N025" },
                    { 21, 4, "Computed", true, "Pork igado", null, 45.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D143; F157; F174; K008; N027" },
                    { 22, 4, "Computed", true, "Pork giniling", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 45.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D039; D143; F157; K008; N025" },
                    { 23, 4, "Computed", true, "Pork steak", null, 60.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D143; F157; K008" },
                    { 24, 4, "Computed", true, "Pork barbecue", null, 35.00m, "1 stick (~60 g cooked)", 60.0m, 1.00m, "stick", 4, "F157" },
                    { 25, 4, "Direct", true, "Lechon paksiw", null, 55.00m, "1 serving", 150.0m, 1.00m, "serving", 2, "R060" },
                    { 26, 4, "Computed", true, "Beef pares", null, 55.00m, "1 serving (no rice/noodles)", 150.0m, 1.00m, "serving", 4, "D143; F015; K008" },
                    { 27, 4, "Computed", true, "Fried chicken", "Vitamin A, vitamin C and carbs kept from provisional values; research recipe omitted vegetables and breading.", 55.00m, "1 piece (~130 g cooked)", 130.0m, 1.00m, "piece", 4, "F091; F093; K008" },
                    { 28, 4, "Computed", true, "Chicken curry", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 55.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D039; F091; F093; K002; K008" },
                    { 29, 4, "Computed", true, "Bicol express", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 55.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D143; F157; K002; K008" },
                    { 30, 4, "Estimate", true, "Corned beef guisado", null, 45.00m, "1 serving", 150.0m, 1.00m, "serving", 6, "R061; D143; K008" },
                    { 31, 4, "Direct", true, "Longganisa", null, 45.00m, "3 pieces (~90 g cooked)", 90.0m, 3.00m, "pieces", 2, "F257" },
                    { 32, 4, "Direct", true, "Tocino", null, 45.00m, "4 slices (~80 g cooked)", 80.0m, 4.00m, "slices", 2, "F245" },
                    { 33, 4, "Computed", true, "Adobong atay", null, 45.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D143; F174; K008; N027" },
                    { 34, 5, "Computed", true, "Fried galunggong", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 40.00m, "1 piece (edible flesh after frying)", 60.0m, 1.00m, "piece", 4, "G105 https://i.fnri.dost.gov.ph/fct/library/report/4085;K008 https://i.fnri.dost.gov.ph/fct/library/report/4268;NaCl Na=39.34% by mass (calculation)" },
                    { 35, 5, "Computed", true, "Escabeche", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 50.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "G145 https://i.fnri.dost.gov.ph/fct/library/report/4125;K008 https://i.fnri.dost.gov.ph/fct/library/report/4268;M043 https://i.fnri.dost.gov.ph/fct/library/report/4314;NaCl Na=39.34% by mass (calculation)" },
                    { 36, 5, "Computed", true, "Sarciadong tilapia", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 45.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "G145 https://i.fnri.dost.gov.ph/fct/library/report/4125;K008 https://i.fnri.dost.gov.ph/fct/library/report/4268;Q050 https://i.fnri.dost.gov.ph/fct/library/report/4409;NaCl Na=39.34% by mass (calculation)" },
                    { 37, 4, "Computed", true, "Pork sisig", null, 88.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D143; F163; F166; F174; K008" },
                    { 38, 4, "Computed", true, "Beef kaldereta", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 85.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D039; F015; F174; K008; N024" },
                    { 39, 4, "Computed", true, "Dinakdakan", null, 90.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D143; F163; F166; F174; N027" },
                    { 40, 4, "Computed", true, "Pork kilawen", null, 90.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "D143; F157; N027" },
                    { 41, 6, "Direct", true, "Turon", null, 15.00m, "1 piece", 60.0m, 1.00m, "piece", 2, "E102 https://i.fnri.dost.gov.ph/fct/library/report/3684" },
                    { 42, 6, "Direct", true, "Boiled saba", null, 10.00m, "1 piece", 60.0m, 1.00m, "piece", 2, "E015 https://i.fnri.dost.gov.ph/fct/library/report/3597" },
                    { 43, 6, "Direct", true, "Banana cue", null, 12.00m, "1 stick", 70.0m, 1.00m, "stick", 2, "E101 https://i.fnri.dost.gov.ph/fct/library/report/3683" },
                    { 44, 6, "Direct", true, "Biscuit pack", null, 15.00m, "1 pack", 30.0m, 1.00m, "pack", 2, "A113 https://i.fnri.dost.gov.ph/fct/library/report/3075" },
                    { 45, 6, "Direct", true, "Kutsinta", null, 10.00m, "2 pieces", 70.0m, 2.00m, "pieces", 2, "A180 https://i.fnri.dost.gov.ph/fct/library/report/3142" },
                    { 46, 6, "Direct", true, "Puto", null, 10.00m, "2 pieces", 60.0m, 2.00m, "pieces", 2, "A177 https://i.fnri.dost.gov.ph/fct/library/report/3139" },
                    { 47, 6, "Computed", true, "Gulaman", null, 15.00m, "1 cup", 240.0m, 1.00m, "cup", 4, "M043 https://i.fnri.dost.gov.ph/fct/library/report/4314;T004 https://i.fnri.dost.gov.ph/fct/library/report/4553" },
                    { 48, 3, "Computed", true, "Adobong sitaw", null, 30.00m, "1 serving (~150 g with sauce)", 150.0m, 1.00m, "serving", 4, "D232 (https://i.fnri.dost.gov.ph/fct/library/report/3511); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); D087; K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 49, 3, "Computed", true, "Ginisang cabbage", null, 25.00m, "1 serving (~150 g)", 150.0m, 1.00m, "serving", 4, "D035 (https://i.fnri.dost.gov.ph/fct/library/report/3314); D039 (https://i.fnri.dost.gov.ph/fct/library/report/3318); F153 (https://i.fnri.dost.gov.ph/fct/library/report/3860); D087; D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 50, 4, "Computed", true, "Tortang giniling", null, 40.00m, "1 piece (~110 g)", 110.0m, 1.00m, "piece", 4, "D039; D143; F157; H003; K008" },
                    { 51, 4, "Computed", true, "Beef tapa", null, 50.00m, "1 serving (~90 g cooked)", 90.0m, 1.00m, "serving", 4, "F015; K008" },
                    { 52, 4, "Computed", true, "Fried pork chop", null, 55.00m, "1 piece", 100.0m, 1.00m, "piece", 4, "F156 https://i.fnri.dost.gov.ph/fct/library/report/3863;NaCl Na=39.34% by mass (calculation)" },
                    { 53, 6, "Computed", true, "Fried lumpia", null, 20.00m, "2 pieces", 50.0m, 2.00m, "pieces", 4, "A200 https://i.fnri.dost.gov.ph/fct/library/report/3162;F156 https://i.fnri.dost.gov.ph/fct/library/report/3863;K008 https://i.fnri.dost.gov.ph/fct/library/report/4268;NaCl Na=39.34% by mass (calculation)" },
                    { 54, 5, "Computed", true, "Sardines guisado", null, 35.00m, "1 serving", 114.0m, 1.00m, "serving", 4, "G203 https://i.fnri.dost.gov.ph/fct/library/report/4183;K008 https://i.fnri.dost.gov.ph/fct/library/report/4268" },
                    { 55, 1, "Computed", true, "Mami soup", null, 45.00m, "1 bowl (~350 g incl. ~215 g broth)", 350.0m, 1.00m, "bowl", 4, "USDA FDC 169732 (Noodles, egg, enriched, cooked); F111 (https://i.fnri.dost.gov.ph/fct/library/report/3818); D087; K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269); N019 (https://i.fnri.dost.gov.ph/fct/library/report/4342); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 56, 1, "Direct", true, "Champorado", null, 25.00m, "1 bowl (chocolate rice porridge with milk)", 300.0m, 1.00m, "bowl", 2, "PhilFCT R012 Rice gruel w/ choc & milk (https://i.fnri.dost.gov.ph/fct/library/report/4432)" },
                    { 57, 3, "Computed", true, "Ginataang gulay", null, 35.00m, "1 serving (~150 g)", 150.0m, 1.00m, "serving", 4, "D225 (https://i.fnri.dost.gov.ph/fct/library/report/3504); D232 (https://i.fnri.dost.gov.ph/fct/library/report/3511); D073 (https://i.fnri.dost.gov.ph/fct/library/report/3352); D139 (https://i.fnri.dost.gov.ph/fct/library/report/3418); K002 (https://i.fnri.dost.gov.ph/fct/library/report/4262); D087; D141 (https://i.fnri.dost.gov.ph/fct/library/report/3420); N011 (https://i.fnri.dost.gov.ph/fct/library/report/4334)" },
                    { 58, 5, "Computed", true, "Sinigang na isda", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 50.00m, "1 bowl with broth", 320.0m, 1.00m, "bowl", 4, "D243 https://i.fnri.dost.gov.ph/fct/library/report/3522;G145 https://i.fnri.dost.gov.ph/fct/library/report/4125;N011 https://i.fnri.dost.gov.ph/fct/library/report/4334" },
                    { 59, 4, "Computed", true, "Pork hamonado", null, 55.00m, "1 serving", 150.0m, 1.00m, "serving", 4, "F156 https://i.fnri.dost.gov.ph/fct/library/report/3863;M043 https://i.fnri.dost.gov.ph/fct/library/report/4314;NaCl Na=39.34% by mass (calculation)" },
                    { 60, 6, "Computed", true, "Puto with cheese", null, 15.00m, "2 pieces", 66.0m, 2.00m, "pieces", 4, "A177 https://i.fnri.dost.gov.ph/fct/library/report/3139;J001 https://i.fnri.dost.gov.ph/fct/library/report/4235" },
                    { 61, 4, "Direct", true, "Hotdog", null, 25.00m, "2 pieces", 90.0m, 2.00m, "pieces", 2, "F253 https://i.fnri.dost.gov.ph/fct/library/report/3960" },
                    { 62, 4, "Direct", true, "Sliced ham", null, 35.00m, "2 slices", 50.0m, 2.00m, "slices", 2, "F231 https://i.fnri.dost.gov.ph/fct/library/report/3938" },
                    { 63, 2, "Computed", true, "Scrambled egg", null, 20.00m, "1 piece egg scrambled (50 g egg + oil)", 55.0m, 1.00m, "piece", 4, "PhilFCT H003 (https://i.fnri.dost.gov.ph/fct/library/report/4215); K009 (https://i.fnri.dost.gov.ph/fct/library/report/4269)" },
                    { 64, 5, "Direct", true, "Fried bangus", null, 50.00m, "1 piece (slice, edible)", 120.0m, 1.00m, "piece", 2, "G076 https://i.fnri.dost.gov.ph/fct/library/report/4056" },
                    { 65, 4, "Computed", true, "Chicken tinola", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 45.00m, "1 bowl with broth", 330.0m, 1.00m, "bowl", 4, "D154 https://i.fnri.dost.gov.ph/fct/library/report/3433;D155 https://i.fnri.dost.gov.ph/fct/library/report/3434;F108 https://i.fnri.dost.gov.ph/fct/library/report/3815;K008 https://i.fnri.dost.gov.ph/fct/library/report/4268;N011 https://i.fnri.dost.gov.ph/fct/library/report/4334" },
                    { 66, 5, "Computed", true, "Sinigang na hipon", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 55.00m, "1 bowl with broth", 320.0m, 1.00m, "bowl", 4, "D243 https://i.fnri.dost.gov.ph/fct/library/report/3522;G113 https://i.fnri.dost.gov.ph/fct/library/report/4093;N011 https://i.fnri.dost.gov.ph/fct/library/report/4334" },
                    { 67, 5, "Computed", true, "Sinigang na bangus", "Vitamin A and C kept from provisional values; research recipe omitted vegetables.", 50.00m, "1 bowl with broth", 320.0m, 1.00m, "bowl", 4, "D243 https://i.fnri.dost.gov.ph/fct/library/report/3522;G074 https://i.fnri.dost.gov.ph/fct/library/report/4054;N011 https://i.fnri.dost.gov.ph/fct/library/report/4334" }
                });

            migrationBuilder.InsertData(
                table: "FoodAllergen",
                columns: new[] { "AllergyId", "FoodId" },
                values: new object[,]
                {
                    { 2, 2 },
                    { 2, 3 },
                    { 3, 3 },
                    { 2, 4 },
                    { 3, 4 },
                    { 6, 5 },
                    { 7, 5 },
                    { 3, 6 },
                    { 3, 7 },
                    { 6, 8 },
                    { 7, 8 },
                    { 1, 9 },
                    { 2, 9 },
                    { 1, 10 },
                    { 3, 10 },
                    { 6, 10 },
                    { 7, 10 },
                    { 2, 11 },
                    { 1, 12 },
                    { 2, 12 },
                    { 1, 13 },
                    { 3, 14 },
                    { 1, 16 },
                    { 2, 17 },
                    { 2, 18 },
                    { 6, 19 },
                    { 7, 19 },
                    { 6, 20 },
                    { 7, 20 },
                    { 6, 21 },
                    { 7, 21 },
                    { 6, 22 },
                    { 7, 22 },
                    { 6, 23 },
                    { 7, 23 },
                    { 6, 24 },
                    { 7, 24 },
                    { 6, 25 },
                    { 7, 25 },
                    { 6, 26 },
                    { 7, 26 },
                    { 3, 27 },
                    { 6, 27 },
                    { 6, 28 },
                    { 1, 29 },
                    { 6, 31 },
                    { 7, 31 },
                    { 6, 32 },
                    { 7, 32 },
                    { 6, 33 },
                    { 7, 33 },
                    { 2, 34 },
                    { 2, 35 },
                    { 2, 36 },
                    { 3, 36 },
                    { 3, 37 },
                    { 6, 37 },
                    { 7, 37 },
                    { 4, 38 },
                    { 3, 39 },
                    { 6, 39 },
                    { 7, 39 },
                    { 6, 41 },
                    { 4, 44 },
                    { 6, 44 },
                    { 6, 45 },
                    { 3, 46 },
                    { 6, 46 },
                    { 6, 48 },
                    { 7, 48 },
                    { 1, 49 },
                    { 3, 50 },
                    { 6, 50 },
                    { 7, 50 },
                    { 6, 51 },
                    { 7, 51 },
                    { 6, 52 },
                    { 7, 52 },
                    { 3, 53 },
                    { 6, 53 },
                    { 7, 53 },
                    { 2, 54 },
                    { 2, 55 },
                    { 3, 55 },
                    { 6, 55 },
                    { 4, 56 },
                    { 1, 57 },
                    { 2, 58 },
                    { 6, 59 },
                    { 7, 59 },
                    { 3, 60 },
                    { 4, 60 },
                    { 6, 60 },
                    { 4, 61 },
                    { 6, 61 },
                    { 7, 61 },
                    { 4, 62 },
                    { 6, 62 },
                    { 7, 62 },
                    { 3, 63 },
                    { 2, 64 },
                    { 2, 65 },
                    { 1, 66 },
                    { 2, 66 },
                    { 2, 67 }
                });

            migrationBuilder.InsertData(
                table: "FoodNutrient",
                columns: new[] { "FoodId", "NutrientId", "AmountPerServing" },
                values: new object[,]
                {
                    { 1, 1, 206.000m },
                    { 1, 2, 3.400m },
                    { 1, 3, 47.500m },
                    { 1, 4, 0.300m },
                    { 1, 5, 5.000m },
                    { 1, 6, 1.000m },
                    { 1, 7, 0.000m },
                    { 1, 8, 0.000m },
                    { 2, 1, 171.000m },
                    { 2, 2, 3.600m },
                    { 2, 3, 38.600m },
                    { 2, 4, 0.200m },
                    { 2, 5, 349.000m },
                    { 2, 6, 0.500m },
                    { 2, 7, 0.000m },
                    { 2, 8, 0.000m },
                    { 3, 1, 254.000m },
                    { 3, 2, 10.600m },
                    { 3, 3, 38.900m },
                    { 3, 4, 6.200m },
                    { 3, 5, 417.000m },
                    { 3, 6, 1.500m },
                    { 3, 7, 40.000m },
                    { 3, 8, 0.000m },
                    { 4, 1, 189.000m },
                    { 4, 2, 6.000m },
                    { 4, 3, 38.400m },
                    { 4, 4, 1.200m },
                    { 4, 5, 1359.000m },
                    { 4, 6, 2.400m },
                    { 4, 7, 15.000m },
                    { 4, 8, 0.000m },
                    { 5, 1, 311.000m },
                    { 5, 2, 7.400m },
                    { 5, 3, 42.400m },
                    { 5, 4, 12.500m },
                    { 5, 5, 344.000m },
                    { 5, 6, 1.900m },
                    { 5, 7, 156.000m },
                    { 5, 8, 9.000m },
                    { 6, 1, 83.000m },
                    { 6, 2, 7.000m },
                    { 6, 3, 0.300m },
                    { 6, 4, 6.000m },
                    { 6, 5, 68.000m },
                    { 6, 6, 0.900m },
                    { 6, 7, 40.000m },
                    { 6, 8, 0.000m },
                    { 7, 1, 114.000m },
                    { 7, 2, 6.200m },
                    { 7, 3, 0.700m },
                    { 7, 4, 9.700m },
                    { 7, 5, 64.000m },
                    { 7, 6, 0.900m },
                    { 7, 7, 101.000m },
                    { 7, 8, 0.000m },
                    { 8, 1, 91.000m },
                    { 8, 2, 2.300m },
                    { 8, 3, 6.000m },
                    { 8, 4, 6.500m },
                    { 8, 5, 340.000m },
                    { 8, 6, 2.000m },
                    { 8, 7, 146.000m },
                    { 8, 8, 13.000m },
                    { 9, 1, 246.000m },
                    { 9, 2, 12.400m },
                    { 9, 3, 26.500m },
                    { 9, 4, 10.000m },
                    { 9, 5, 169.000m },
                    { 9, 6, 3.100m },
                    { 9, 7, 83.000m },
                    { 9, 8, 15.000m },
                    { 10, 1, 145.000m },
                    { 10, 2, 5.500m },
                    { 10, 3, 8.800m },
                    { 10, 4, 9.800m },
                    { 10, 5, 237.000m },
                    { 10, 6, 1.100m },
                    { 10, 7, 500.000m },
                    { 10, 8, 30.000m },
                    { 11, 1, 159.000m },
                    { 11, 2, 4.500m },
                    { 11, 3, 14.200m },
                    { 11, 4, 9.300m },
                    { 11, 5, 166.000m },
                    { 11, 6, 1.000m },
                    { 11, 7, 19.000m },
                    { 11, 8, 15.000m },
                    { 12, 1, 126.000m },
                    { 12, 2, 4.100m },
                    { 12, 3, 11.400m },
                    { 12, 4, 7.000m },
                    { 12, 5, 174.000m },
                    { 12, 6, 1.800m },
                    { 12, 7, 88.000m },
                    { 12, 8, 4.000m },
                    { 13, 1, 283.000m },
                    { 13, 2, 8.300m },
                    { 13, 3, 9.500m },
                    { 13, 4, 23.600m },
                    { 13, 5, 156.000m },
                    { 13, 6, 4.800m },
                    { 13, 7, 489.000m },
                    { 13, 8, 81.000m },
                    { 14, 1, 152.000m },
                    { 14, 2, 7.400m },
                    { 14, 3, 6.200m },
                    { 14, 4, 10.900m },
                    { 14, 5, 241.000m },
                    { 14, 6, 1.200m },
                    { 14, 7, 105.000m },
                    { 14, 8, 3.000m },
                    { 15, 1, 32.000m },
                    { 15, 2, 0.800m },
                    { 15, 3, 6.800m },
                    { 15, 4, 0.100m },
                    { 15, 5, 123.000m },
                    { 15, 6, 0.300m },
                    { 15, 7, 5.000m },
                    { 15, 8, 3.000m },
                    { 16, 1, 180.000m },
                    { 16, 2, 5.400m },
                    { 16, 3, 15.200m },
                    { 16, 4, 10.800m },
                    { 16, 5, 128.000m },
                    { 16, 6, 1.500m },
                    { 16, 7, 62.000m },
                    { 16, 8, 4.000m },
                    { 17, 1, 218.000m },
                    { 17, 2, 10.600m },
                    { 17, 3, 1.400m },
                    { 17, 4, 18.900m },
                    { 17, 5, 735.000m },
                    { 17, 6, 0.900m },
                    { 17, 7, 180.000m },
                    { 17, 8, 20.000m },
                    { 18, 1, 228.000m },
                    { 18, 2, 12.300m },
                    { 18, 3, 1.400m },
                    { 18, 4, 19.300m },
                    { 18, 5, 740.000m },
                    { 18, 6, 1.000m },
                    { 18, 7, 200.000m },
                    { 18, 8, 18.000m },
                    { 19, 1, 214.000m },
                    { 19, 2, 19.500m },
                    { 19, 3, 0.100m },
                    { 19, 4, 15.100m },
                    { 19, 5, 434.000m },
                    { 19, 6, 1.200m },
                    { 19, 7, 30.000m },
                    { 19, 8, 2.000m },
                    { 20, 1, 224.000m },
                    { 20, 2, 11.900m },
                    { 20, 3, 5.700m },
                    { 20, 4, 17.100m },
                    { 20, 5, 585.000m },
                    { 20, 6, 3.500m },
                    { 20, 7, 60.000m },
                    { 20, 8, 6.000m },
                    { 21, 1, 233.000m },
                    { 21, 2, 14.200m },
                    { 21, 3, 2.600m },
                    { 21, 4, 18.500m },
                    { 21, 5, 428.000m },
                    { 21, 6, 5.000m },
                    { 21, 7, 2869.000m },
                    { 21, 8, 6.000m },
                    { 22, 1, 315.000m },
                    { 22, 2, 16.000m },
                    { 22, 3, 4.200m },
                    { 22, 4, 26.000m },
                    { 22, 5, 529.000m },
                    { 22, 6, 1.400m },
                    { 22, 7, 60.000m },
                    { 22, 8, 8.000m },
                    { 23, 1, 340.000m },
                    { 23, 2, 17.700m },
                    { 23, 3, 3.500m },
                    { 23, 4, 28.300m },
                    { 23, 5, 434.000m },
                    { 23, 6, 1.600m },
                    { 23, 7, 150.000m },
                    { 23, 8, 0.800m },
                    { 24, 1, 219.000m },
                    { 24, 2, 12.100m },
                    { 24, 3, 6.000m },
                    { 24, 4, 16.200m },
                    { 24, 5, 189.000m },
                    { 24, 6, 0.900m },
                    { 24, 7, 105.000m },
                    { 24, 8, 0.000m },
                    { 25, 1, 321.000m },
                    { 25, 2, 19.200m },
                    { 25, 3, 9.600m },
                    { 25, 4, 22.800m },
                    { 25, 5, 489.000m },
                    { 25, 6, 2.100m },
                    { 25, 7, 2258.000m },
                    { 25, 8, 0.000m },
                    { 26, 1, 177.000m },
                    { 26, 2, 16.300m },
                    { 26, 3, 9.400m },
                    { 26, 4, 8.200m },
                    { 26, 5, 418.000m },
                    { 26, 6, 2.100m },
                    { 26, 7, 4.000m },
                    { 26, 8, 0.300m },
                    { 27, 1, 275.000m },
                    { 27, 2, 21.400m },
                    { 27, 3, 12.000m },
                    { 27, 4, 21.100m },
                    { 27, 5, 389.000m },
                    { 27, 6, 1.300m },
                    { 27, 7, 20.000m },
                    { 27, 8, 3.000m },
                    { 28, 1, 256.000m },
                    { 28, 2, 15.500m },
                    { 28, 3, 2.300m },
                    { 28, 4, 20.600m },
                    { 28, 5, 427.000m },
                    { 28, 6, 1.300m },
                    { 28, 7, 120.000m },
                    { 28, 8, 8.000m },
                    { 29, 1, 398.000m },
                    { 29, 2, 15.000m },
                    { 29, 3, 2.100m },
                    { 29, 4, 36.700m },
                    { 29, 5, 424.000m },
                    { 29, 6, 1.800m },
                    { 29, 7, 120.000m },
                    { 29, 8, 12.000m },
                    { 30, 1, 276.000m },
                    { 30, 2, 16.800m },
                    { 30, 3, 11.100m },
                    { 30, 4, 18.200m },
                    { 30, 5, 577.000m },
                    { 30, 6, 2.900m },
                    { 30, 7, 88.000m },
                    { 30, 8, 0.500m },
                    { 31, 1, 284.000m },
                    { 31, 2, 10.600m },
                    { 31, 3, 14.200m },
                    { 31, 4, 20.400m },
                    { 31, 5, 643.000m },
                    { 31, 6, 1.400m },
                    { 31, 7, 52.000m },
                    { 31, 8, 0.000m },
                    { 32, 1, 165.000m },
                    { 32, 2, 9.000m },
                    { 32, 3, 20.700m },
                    { 32, 4, 5.100m },
                    { 32, 5, 830.000m },
                    { 32, 6, 0.500m },
                    { 32, 7, 1.000m },
                    { 32, 8, 0.000m },
                    { 33, 1, 171.000m },
                    { 33, 2, 18.200m },
                    { 33, 3, 7.000m },
                    { 33, 4, 7.800m },
                    { 33, 5, 461.000m },
                    { 33, 6, 17.000m },
                    { 33, 7, 11145.000m },
                    { 33, 8, 23.300m },
                    { 34, 1, 106.000m },
                    { 34, 2, 14.300m },
                    { 34, 3, 0.000m },
                    { 34, 4, 5.400m },
                    { 34, 5, 258.000m },
                    { 34, 6, 0.800m },
                    { 34, 7, 40.000m },
                    { 34, 8, 0.000m },
                    { 35, 1, 186.000m },
                    { 35, 2, 15.600m },
                    { 35, 3, 10.100m },
                    { 35, 4, 9.200m },
                    { 35, 5, 450.000m },
                    { 35, 6, 1.000m },
                    { 35, 7, 90.000m },
                    { 35, 8, 10.000m },
                    { 36, 1, 154.000m },
                    { 36, 2, 15.700m },
                    { 36, 3, 2.000m },
                    { 36, 4, 9.300m },
                    { 36, 5, 432.000m },
                    { 36, 6, 0.900m },
                    { 36, 7, 80.000m },
                    { 36, 8, 4.000m },
                    { 37, 1, 393.000m },
                    { 37, 2, 15.700m },
                    { 37, 3, 4.700m },
                    { 37, 4, 34.600m },
                    { 37, 5, 460.000m },
                    { 37, 6, 3.900m },
                    { 37, 7, 1150.000m },
                    { 37, 8, 2.800m },
                    { 38, 1, 165.000m },
                    { 38, 2, 18.200m },
                    { 38, 3, 4.100m },
                    { 38, 4, 8.500m },
                    { 38, 5, 516.000m },
                    { 38, 6, 3.800m },
                    { 38, 7, 60.000m },
                    { 38, 8, 5.000m },
                    { 39, 1, 372.000m },
                    { 39, 2, 15.400m },
                    { 39, 3, 4.700m },
                    { 39, 4, 32.400m },
                    { 39, 5, 485.000m },
                    { 39, 6, 3.800m },
                    { 39, 7, 1154.000m },
                    { 39, 8, 2.800m },
                    { 40, 1, 261.000m },
                    { 40, 2, 15.800m },
                    { 40, 3, 2.300m },
                    { 40, 4, 21.000m },
                    { 40, 5, 427.000m },
                    { 40, 6, 1.300m },
                    { 40, 7, 135.000m },
                    { 40, 8, 0.500m },
                    { 41, 1, 155.000m },
                    { 41, 2, 1.400m },
                    { 41, 3, 28.800m },
                    { 41, 4, 3.800m },
                    { 41, 5, 53.000m },
                    { 41, 6, 0.900m },
                    { 41, 7, 1.000m },
                    { 41, 8, 0.000m },
                    { 42, 1, 95.000m },
                    { 42, 2, 0.700m },
                    { 42, 3, 23.200m },
                    { 42, 4, 0.000m },
                    { 42, 5, 1.000m },
                    { 42, 6, 0.700m },
                    { 42, 7, 8.000m },
                    { 42, 8, 15.000m },
                    { 43, 1, 128.000m },
                    { 43, 2, 1.400m },
                    { 43, 3, 26.500m },
                    { 43, 4, 1.800m },
                    { 43, 5, 4.000m },
                    { 43, 6, 1.100m },
                    { 43, 7, 24.000m },
                    { 43, 8, 0.000m },
                    { 44, 1, 145.000m },
                    { 44, 2, 2.200m },
                    { 44, 3, 20.600m },
                    { 44, 4, 5.900m },
                    { 44, 5, 233.000m },
                    { 44, 6, 0.800m },
                    { 44, 7, 0.000m },
                    { 44, 8, 0.000m },
                    { 45, 1, 116.000m },
                    { 45, 2, 1.100m },
                    { 45, 3, 22.700m },
                    { 45, 4, 2.200m },
                    { 45, 5, 55.000m },
                    { 45, 6, 3.200m },
                    { 45, 7, 0.000m },
                    { 45, 8, 0.000m },
                    { 46, 1, 128.000m },
                    { 46, 2, 1.700m },
                    { 46, 3, 29.900m },
                    { 46, 4, 0.200m },
                    { 46, 5, 135.000m },
                    { 46, 6, 1.600m },
                    { 46, 7, 12.000m },
                    { 46, 8, 0.000m },
                    { 47, 1, 93.000m },
                    { 47, 2, 0.600m },
                    { 47, 3, 22.500m },
                    { 47, 4, 0.100m },
                    { 47, 5, 27.000m },
                    { 47, 6, 1.100m },
                    { 47, 7, 0.000m },
                    { 47, 8, 0.000m },
                    { 48, 1, 132.000m },
                    { 48, 2, 5.600m },
                    { 48, 3, 7.500m },
                    { 48, 4, 8.900m },
                    { 48, 5, 219.000m },
                    { 48, 6, 1.500m },
                    { 48, 7, 49.000m },
                    { 48, 8, 4.000m },
                    { 49, 1, 124.000m },
                    { 49, 2, 3.800m },
                    { 49, 3, 8.700m },
                    { 49, 4, 8.200m },
                    { 49, 5, 176.000m },
                    { 49, 6, 1.200m },
                    { 49, 7, 104.000m },
                    { 49, 8, 34.000m },
                    { 50, 1, 259.000m },
                    { 50, 2, 14.200m },
                    { 50, 3, 3.000m },
                    { 50, 4, 21.200m },
                    { 50, 5, 368.000m },
                    { 50, 6, 1.600m },
                    { 50, 7, 251.000m },
                    { 50, 8, 0.300m },
                    { 51, 1, 191.000m },
                    { 51, 2, 23.100m },
                    { 51, 3, 3.000m },
                    { 51, 4, 9.600m },
                    { 51, 5, 464.000m },
                    { 51, 6, 2.800m },
                    { 51, 7, 5.000m },
                    { 51, 8, 0.000m },
                    { 52, 1, 239.000m },
                    { 52, 2, 14.200m },
                    { 52, 3, 0.000m },
                    { 52, 4, 20.200m },
                    { 52, 5, 391.000m },
                    { 52, 6, 1.200m },
                    { 52, 7, 25.000m },
                    { 52, 8, 0.000m },
                    { 53, 1, 146.000m },
                    { 53, 2, 5.200m },
                    { 53, 3, 10.800m },
                    { 53, 4, 9.100m },
                    { 53, 5, 159.000m },
                    { 53, 6, 1.100m },
                    { 53, 7, 6.000m },
                    { 53, 8, 0.000m },
                    { 54, 1, 132.000m },
                    { 54, 2, 10.700m },
                    { 54, 3, 3.000m },
                    { 54, 4, 8.700m },
                    { 54, 5, 342.000m },
                    { 54, 6, 2.600m },
                    { 54, 7, 670.000m },
                    { 54, 8, 0.000m },
                    { 55, 1, 225.000m },
                    { 55, 2, 16.100m },
                    { 55, 3, 23.200m },
                    { 55, 4, 7.500m },
                    { 55, 5, 654.000m },
                    { 55, 6, 2.800m },
                    { 55, 7, 15.000m },
                    { 55, 8, 1.000m },
                    { 56, 1, 291.000m },
                    { 56, 2, 5.100m },
                    { 56, 3, 66.000m },
                    { 56, 4, 0.600m },
                    { 56, 5, 39.000m },
                    { 56, 6, 0.000m },
                    { 56, 7, 45.000m },
                    { 56, 8, 0.000m },
                    { 57, 1, 192.000m },
                    { 57, 2, 4.200m },
                    { 57, 3, 11.700m },
                    { 57, 4, 14.200m },
                    { 57, 5, 167.000m },
                    { 57, 6, 1.500m },
                    { 57, 7, 38.000m },
                    { 57, 8, 4.000m },
                    { 58, 1, 110.000m },
                    { 58, 2, 17.500m },
                    { 58, 3, 1.900m },
                    { 58, 4, 3.600m },
                    { 58, 5, 382.000m },
                    { 58, 6, 1.800m },
                    { 58, 7, 120.000m },
                    { 58, 8, 14.000m },
                    { 59, 1, 274.000m },
                    { 59, 2, 14.400m },
                    { 59, 3, 8.400m },
                    { 59, 4, 20.200m },
                    { 59, 5, 480.000m },
                    { 59, 6, 1.400m },
                    { 59, 7, 25.000m },
                    { 59, 8, 0.000m },
                    { 60, 1, 152.000m },
                    { 60, 2, 3.700m },
                    { 60, 3, 28.700m },
                    { 60, 4, 2.400m },
                    { 60, 5, 260.000m },
                    { 60, 6, 1.600m },
                    { 60, 7, 18.000m },
                    { 60, 8, 0.000m },
                    { 61, 1, 203.000m },
                    { 61, 2, 12.100m },
                    { 61, 3, 4.300m },
                    { 61, 4, 15.300m },
                    { 61, 5, 628.000m },
                    { 61, 6, 5.400m },
                    { 61, 7, 4.000m },
                    { 61, 8, 0.000m },
                    { 62, 1, 58.000m },
                    { 62, 2, 5.300m },
                    { 62, 3, 4.300m },
                    { 62, 4, 2.200m },
                    { 62, 5, 604.000m },
                    { 62, 6, 0.600m },
                    { 62, 7, 2.000m },
                    { 62, 8, 0.000m },
                    { 63, 1, 114.000m },
                    { 63, 2, 6.200m },
                    { 63, 3, 0.700m },
                    { 63, 4, 9.700m },
                    { 63, 5, 64.000m },
                    { 63, 6, 0.900m },
                    { 63, 7, 101.000m },
                    { 63, 8, 0.000m },
                    { 64, 1, 226.000m },
                    { 64, 2, 28.300m },
                    { 64, 3, 0.000m },
                    { 64, 4, 12.500m },
                    { 64, 5, 127.000m },
                    { 64, 6, 1.200m },
                    { 64, 7, 102.000m },
                    { 64, 8, 0.000m },
                    { 65, 1, 249.000m },
                    { 65, 2, 19.800m },
                    { 65, 3, 5.900m },
                    { 65, 4, 16.300m },
                    { 65, 5, 385.000m },
                    { 65, 6, 1.900m },
                    { 65, 7, 180.000m },
                    { 65, 8, 20.000m },
                    { 66, 1, 87.000m },
                    { 66, 2, 16.400m },
                    { 66, 3, 3.500m },
                    { 66, 4, 0.800m },
                    { 66, 5, 437.000m },
                    { 66, 6, 2.200m },
                    { 66, 7, 120.000m },
                    { 66, 8, 14.000m },
                    { 67, 1, 137.000m },
                    { 67, 2, 19.100m },
                    { 67, 3, 1.900m },
                    { 67, 4, 5.900m },
                    { 67, 5, 395.000m },
                    { 67, 6, 2.200m },
                    { 67, 7, 120.000m },
                    { 67, 8, 14.000m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccessLog_ViewedUserId",
                table: "AccessLog",
                column: "ViewedUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AccessLog_ViewerId",
                table: "AccessLog",
                column: "ViewerId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivityLevel_Code",
                table: "ActivityLevel",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Allergy_Name",
                table: "Allergy",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppRoleClaims_RoleId",
                table: "AppRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AppRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppUserClaims_UserId",
                table: "AppUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppUserLogins_UserId",
                table: "AppUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppUserRoles_RoleId",
                table: "AppUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AppUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AppUsers_NormalizedEmail",
                table: "AppUsers",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FoodAllergen_AllergyId",
                table: "FoodAllergen",
                column: "AllergyId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodCategory_Name",
                table: "FoodCategory",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FoodIngredient_IngredientId",
                table: "FoodIngredient",
                column: "IngredientId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodItem_CategoryId",
                table: "FoodItem",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodItem_Name",
                table: "FoodItem",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FoodItem_SourceId",
                table: "FoodItem",
                column: "SourceId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodNutrient_NutrientId",
                table: "FoodNutrient",
                column: "NutrientId");

            migrationBuilder.CreateIndex(
                name: "IX_FoodSource_Name",
                table: "FoodSource",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HealthCondition_Name",
                table: "HealthCondition",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntakeLog_FoodId",
                table: "IntakeLog",
                column: "FoodId");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeLog_MealTypeId",
                table: "IntakeLog",
                column: "MealTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_IntakeLog_UserId_LogDate",
                table: "IntakeLog",
                columns: new[] { "UserId", "LogDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MealPlan_UserId",
                table: "MealPlan",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_MealPlanDetail_FoodId",
                table: "MealPlanDetail",
                column: "FoodId");

            migrationBuilder.CreateIndex(
                name: "IX_MealPlanDetail_MealTypeId",
                table: "MealPlanDetail",
                column: "MealTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_MealPlanDetail_PlanId",
                table: "MealPlanDetail",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_MealType_Name",
                table: "MealType",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Nutrient_Code",
                table: "Nutrient",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_FoodId",
                table: "PriceHistory",
                column: "FoodId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_UpdatedBy",
                table: "PriceHistory",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ProgressLog_UserId_LogDate",
                table: "ProgressLog",
                columns: new[] { "UserId", "LogDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SwapHistory_DetailId",
                table: "SwapHistory",
                column: "DetailId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapHistory_OriginalFoodId",
                table: "SwapHistory",
                column: "OriginalFoodId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapHistory_SuggestedFoodId",
                table: "SwapHistory",
                column: "SuggestedFoodId");

            migrationBuilder.CreateIndex(
                name: "IX_SwapHistory_UserId",
                table: "SwapHistory",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserAllergy_AllergyId",
                table: "UserAllergy",
                column: "AllergyId");

            migrationBuilder.CreateIndex(
                name: "IX_UserHealthCondition_ConditionId",
                table: "UserHealthCondition",
                column: "ConditionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserProfile_ActivityLevelId",
                table: "UserProfile",
                column: "ActivityLevelId");

            migrationBuilder.CreateIndex(
                name: "IX_UserProfile_UserId",
                table: "UserProfile",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccessLog");

            migrationBuilder.DropTable(
                name: "AppRoleClaims");

            migrationBuilder.DropTable(
                name: "AppUserClaims");

            migrationBuilder.DropTable(
                name: "AppUserLogins");

            migrationBuilder.DropTable(
                name: "AppUserRoles");

            migrationBuilder.DropTable(
                name: "AppUserTokens");

            migrationBuilder.DropTable(
                name: "FoodAllergen");

            migrationBuilder.DropTable(
                name: "FoodIngredient");

            migrationBuilder.DropTable(
                name: "FoodNutrient");

            migrationBuilder.DropTable(
                name: "IntakeLog");

            migrationBuilder.DropTable(
                name: "PriceHistory");

            migrationBuilder.DropTable(
                name: "ProgressLog");

            migrationBuilder.DropTable(
                name: "SwapHistory");

            migrationBuilder.DropTable(
                name: "UserAllergy");

            migrationBuilder.DropTable(
                name: "UserHealthCondition");

            migrationBuilder.DropTable(
                name: "AppRoles");

            migrationBuilder.DropTable(
                name: "Ingredient");

            migrationBuilder.DropTable(
                name: "Nutrient");

            migrationBuilder.DropTable(
                name: "MealPlanDetail");

            migrationBuilder.DropTable(
                name: "Allergy");

            migrationBuilder.DropTable(
                name: "HealthCondition");

            migrationBuilder.DropTable(
                name: "UserProfile");

            migrationBuilder.DropTable(
                name: "FoodItem");

            migrationBuilder.DropTable(
                name: "MealPlan");

            migrationBuilder.DropTable(
                name: "MealType");

            migrationBuilder.DropTable(
                name: "ActivityLevel");

            migrationBuilder.DropTable(
                name: "FoodCategory");

            migrationBuilder.DropTable(
                name: "FoodSource");

            migrationBuilder.DropTable(
                name: "AppUsers");
        }
    }
}
