using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DashboardApi.Migrations
{
    /// <inheritdoc />
    public partial class LimitesOperacionales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "VariableName",
                table: "Limits_Values",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<string>(
                name: "VariableKey",
                table: "Limits_Values",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.InsertData(
                table: "Limits_Values",
                columns: new[] { "Id", "DateRegistered", "MaxValue", "MinValue", "VariableKey", "VariableName" },
                values: new object[,]
                {
                    { 1L, new DateTime(2026, 12, 16, 12, 0, 0, 0, DateTimeKind.Utc), 35m, -35m, "temperatureC", "Temperatura" },
                    { 2L, new DateTime(2026, 12, 16, 12, 0, 0, 0, DateTimeKind.Utc), 0.5m, 0m, "h2S", "H2S" },
                    { 3L, new DateTime(2026, 12, 16, 12, 0, 0, 0, DateTimeKind.Utc), 7.5m, 5m, "ph", "pH" },
                    { 4L, new DateTime(2026, 12, 16, 12, 0, 0, 0, DateTimeKind.Utc), 5000m, 0m, "conductivity", "Conductividad" },
                    { 5L, new DateTime(2026, 12, 16, 12, 0, 0, 0, DateTimeKind.Utc), 500m, 0m, "alkalinity", "Alcalinidad" },
                    { 6L, new DateTime(2026, 12, 16, 12, 0, 0, 0, DateTimeKind.Utc), 150m, 0m, "calcium", "Calcio" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Limits_Values_VariableKey",
                table: "Limits_Values",
                column: "VariableKey",
                unique: true,
                filter: "[VariableKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Limits_Values_VariableName",
                table: "Limits_Values",
                column: "VariableName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Limits_Values_VariableKey",
                table: "Limits_Values");

            migrationBuilder.DropIndex(
                name: "IX_Limits_Values_VariableName",
                table: "Limits_Values");

            migrationBuilder.DeleteData(
                table: "Limits_Values",
                keyColumn: "Id",
                keyValue: 1L);

            migrationBuilder.DeleteData(
                table: "Limits_Values",
                keyColumn: "Id",
                keyValue: 2L);

            migrationBuilder.DeleteData(
                table: "Limits_Values",
                keyColumn: "Id",
                keyValue: 3L);

            migrationBuilder.DeleteData(
                table: "Limits_Values",
                keyColumn: "Id",
                keyValue: 4L);

            migrationBuilder.DeleteData(
                table: "Limits_Values",
                keyColumn: "Id",
                keyValue: 5L);

            migrationBuilder.DeleteData(
                table: "Limits_Values",
                keyColumn: "Id",
                keyValue: 6L);

            migrationBuilder.DropColumn(
                name: "VariableKey",
                table: "Limits_Values");

            migrationBuilder.AlterColumn<string>(
                name: "VariableName",
                table: "Limits_Values",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
        }
    }
}
