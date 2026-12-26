using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NutriTipid.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanSolver : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StudyCode",
                table: "UserProfile",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "StudyConsent",
                table: "UserProfile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SolveMs",
                table: "MealPlan",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Solver",
                table: "MealPlan",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.InsertData(
                table: "HealthCondition",
                columns: new[] { "ConditionId", "Name", "SolverAction" },
                values: new object[,]
                {
                    { 4, "Kidney disease", "BLOCK_GOAL_CHANGE" },
                    { 5, "Heart disease", "BLOCK_GOAL_CHANGE" },
                    { 6, "Fatty liver", "BLOCK_GOAL_CHANGE" },
                    { 7, "Another serious illness", "BLOCK_GOAL_CHANGE" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserProfile_StudyCode",
                table: "UserProfile",
                column: "StudyCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserProfile_StudyCode",
                table: "UserProfile");

            migrationBuilder.DeleteData(
                table: "HealthCondition",
                keyColumn: "ConditionId",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "HealthCondition",
                keyColumn: "ConditionId",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "HealthCondition",
                keyColumn: "ConditionId",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "HealthCondition",
                keyColumn: "ConditionId",
                keyValue: 7);

            migrationBuilder.DropColumn(
                name: "StudyCode",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "StudyConsent",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "SolveMs",
                table: "MealPlan");

            migrationBuilder.DropColumn(
                name: "Solver",
                table: "MealPlan");
        }
    }
}
