using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMacro.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddFoodSourceReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "source_food_code",
                table: "foods",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_ref",
                table: "foods",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_foods_source_code",
                table: "foods",
                columns: new[] { "source", "source_food_code" },
                unique: true,
                filter: "([source_food_code] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_foods_source_code",
                table: "foods");

            migrationBuilder.DropColumn(
                name: "source_food_code",
                table: "foods");

            migrationBuilder.DropColumn(
                name: "source_ref",
                table: "foods");
        }
    }
}
