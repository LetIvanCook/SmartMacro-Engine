using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMacro.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMealLogNoteAndSlotIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "meal_logs",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_meallog_user_date_slot",
                table: "meal_logs",
                columns: new[] { "user_id", "log_date", "meal_slot" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_meallog_user_date_slot",
                table: "meal_logs");

            migrationBuilder.DropColumn(
                name: "note",
                table: "meal_logs");
        }
    }
}
