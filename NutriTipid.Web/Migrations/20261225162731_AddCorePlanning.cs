using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NutriTipid.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCorePlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Kept",
                table: "MealPlanDetail",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ExtraRice",
                table: "MealPlan",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SoldAt",
                table: "FoodItem",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DayBudget",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    BudgetDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DayBudget", x => new { x.UserId, x.BudgetDate });
                    table.CheckConstraint("CK_DayBudget_Amount", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_DayBudget_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DishReport",
                columns: table => new
                {
                    ReportId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    FoodId = table.Column<int>(type: "integer", nullable: false),
                    ReportDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ClearedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DishReport", x => x.ReportId);
                    table.ForeignKey(
                        name: "FK_DishReport_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DishReport_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserHiddenFood",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    FoodId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserHiddenFood", x => new { x.UserId, x.FoodId });
                    table.ForeignKey(
                        name: "FK_UserHiddenFood_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserHiddenFood_FoodItem_FoodId",
                        column: x => x.FoodId,
                        principalTable: "FoodItem",
                        principalColumn: "FoodId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 1,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 2,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 3,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 4,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 5,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 6,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 7,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 8,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 9,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 10,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 11,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 12,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 13,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 14,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 15,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 16,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 17,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 18,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 19,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 20,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 21,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 22,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 23,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 24,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 25,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 26,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 27,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 28,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 29,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 30,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 31,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 32,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 33,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 34,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 35,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 36,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 37,
                column: "SoldAt",
                value: "Canteen");

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 38,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 39,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 40,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 41,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 42,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 43,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 44,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 45,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 46,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 47,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 48,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 49,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 50,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 51,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 52,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 53,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 54,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 55,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 56,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 57,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 58,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 59,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 60,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 61,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 62,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 63,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 64,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 65,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 66,
                column: "SoldAt",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 67,
                column: "SoldAt",
                value: null);

            migrationBuilder.AddCheckConstraint(
                name: "CK_FoodItem_SoldAt",
                table: "FoodItem",
                sql: "\"SoldAt\" IN ('Canteen', 'Carinderia', 'Both')");

            migrationBuilder.CreateIndex(
                name: "IX_DishReport_FoodId",
                table: "DishReport",
                column: "FoodId");

            migrationBuilder.CreateIndex(
                name: "IX_DishReport_UserId_FoodId_ReportDate",
                table: "DishReport",
                columns: new[] { "UserId", "FoodId", "ReportDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserHiddenFood_FoodId",
                table: "UserHiddenFood",
                column: "FoodId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DayBudget");

            migrationBuilder.DropTable(
                name: "DishReport");

            migrationBuilder.DropTable(
                name: "UserHiddenFood");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FoodItem_SoldAt",
                table: "FoodItem");

            migrationBuilder.DropColumn(
                name: "Kept",
                table: "MealPlanDetail");

            migrationBuilder.DropColumn(
                name: "ExtraRice",
                table: "MealPlan");

            migrationBuilder.DropColumn(
                name: "SoldAt",
                table: "FoodItem");
        }
    }
}
