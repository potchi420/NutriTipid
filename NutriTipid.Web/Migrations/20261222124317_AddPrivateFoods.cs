using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriTipid.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddPrivateFoods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FoodItem_Name",
                table: "FoodItem");

            migrationBuilder.AddColumn<int>(
                name: "OwnerUserId",
                table: "FoodItem",
                type: "integer",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 1,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 2,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 3,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 4,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 5,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 6,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 7,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 8,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 9,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 10,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 11,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 12,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 13,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 14,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 15,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 16,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 17,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 18,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 19,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 20,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 21,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 22,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 23,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 24,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 25,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 26,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 27,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 28,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 29,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 30,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 31,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 32,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 33,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 34,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 35,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 36,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 37,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 38,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 39,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 40,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 41,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 42,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 43,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 44,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 45,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 46,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 47,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 48,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 49,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 50,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 51,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 52,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 53,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 54,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 55,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 56,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 57,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 58,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 59,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 60,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 61,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 62,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 63,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 64,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 65,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 66,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.UpdateData(
                table: "FoodItem",
                keyColumn: "FoodId",
                keyValue: 67,
                column: "OwnerUserId",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_FoodItem_Name",
                table: "FoodItem",
                column: "Name",
                unique: true,
                filter: "\"OwnerUserId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FoodItem_OwnerUserId",
                table: "FoodItem",
                column: "OwnerUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_FoodItem_AppUsers_OwnerUserId",
                table: "FoodItem",
                column: "OwnerUserId",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FoodItem_AppUsers_OwnerUserId",
                table: "FoodItem");

            migrationBuilder.DropIndex(
                name: "IX_FoodItem_Name",
                table: "FoodItem");

            migrationBuilder.DropIndex(
                name: "IX_FoodItem_OwnerUserId",
                table: "FoodItem");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "FoodItem");

            migrationBuilder.CreateIndex(
                name: "IX_FoodItem_Name",
                table: "FoodItem",
                column: "Name",
                unique: true);
        }
    }
}
