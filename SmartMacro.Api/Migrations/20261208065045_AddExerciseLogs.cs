using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartMacro.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddExerciseLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exercise_logs",
                columns: table => new
                {
                    exercise_log_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    log_date = table.Column<DateOnly>(type: "date", nullable: false),
                    exercise_type = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    compendium_code = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: true),
                    exercise_name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    duration_minutes = table.Column<int>(type: "int", nullable: true),
                    met = table.Column<decimal>(type: "decimal(4,1)", nullable: true),
                    body_weight_kg = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    estimated_kcal = table.Column<decimal>(type: "decimal(7,2)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false, defaultValueSql: "(sysdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exercise_logs", x => x.exercise_log_id);
                    table.ForeignKey(
                        name: "FK_exercise_logs_user",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exercise_sets",
                columns: table => new
                {
                    exercise_set_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    exercise_log_id = table.Column<long>(type: "bigint", nullable: false),
                    set_number = table.Column<short>(type: "smallint", nullable: false),
                    reps = table.Column<short>(type: "smallint", nullable: false),
                    weight_kg = table.Column<decimal>(type: "decimal(5,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exercise_sets", x => x.exercise_set_id);
                    table.ForeignKey(
                        name: "FK_exercise_sets_log",
                        column: x => x.exercise_log_id,
                        principalTable: "exercise_logs",
                        principalColumn: "exercise_log_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_exercise_logs_user_date",
                table: "exercise_logs",
                columns: new[] { "user_id", "log_date" });

            migrationBuilder.CreateIndex(
                name: "UQ_exercise_sets_log_number",
                table: "exercise_sets",
                columns: new[] { "exercise_log_id", "set_number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exercise_sets");

            migrationBuilder.DropTable(
                name: "exercise_logs");
        }
    }
}
