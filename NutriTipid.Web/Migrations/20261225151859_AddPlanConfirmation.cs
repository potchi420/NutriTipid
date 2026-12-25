using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriTipid.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanConfirmation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PlanSlot",
                table: "IntakeLog",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntakeLog_UserId_LogDate_PlanSlot_FoodId",
                table: "IntakeLog",
                columns: new[] { "UserId", "LogDate", "PlanSlot", "FoodId" },
                unique: true,
                filter: "\"PlanSlot\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_IntakeLog_UserId_LogDate_PlanSlot_FoodId",
                table: "IntakeLog");

            migrationBuilder.DropColumn(
                name: "PlanSlot",
                table: "IntakeLog");
        }
    }
}
